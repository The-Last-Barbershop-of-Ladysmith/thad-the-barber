using System.Globalization;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.Booking.Exceptions;
using ThadTheBarber.Api.Features.Booking.Models;
using ThadTheBarber.Api.Features.Booking.Services;
using ThadTheBarber.Api.Square.Configuration;
using ThadTheBarber.Api.Square.Exceptions;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.Booking.Services;

/// <summary>
/// The clock starts at 11:10 shop time on 2026-10-06, a day before the booking; see <c>AvailabilityServiceTests</c>.
/// The fake Square cancels and reschedules like Square does (see <see cref="FakeSquareService"/>).
/// </summary>
public sealed class ManageBookingServiceTests
{
    private static readonly DateTimeOffset now = Instant("2026-10-06T15:10:00Z");
    private static readonly DateTimeOffset bookedTime = Instant("2026-10-07T13:30:00Z");
    private static readonly DateTimeOffset newTime = Instant("2026-10-08T14:00:00Z");

    private readonly FakeSquareService _square = new();
    private readonly FakeTimeProvider _time = new(now);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnUpcomingBookingShowsItsTimeTheBookersDetailsAndCanChange()
    {
        _square.Customers.Add(new SquareCustomer("CUSTOMER0TEST0000000000001", "Åsa O'Neil-Søn", "+15550100164"));
        Appointment appointment = await BookAsync(bookedTime);

        ManagedBooking booking = await Service().GetAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        Assert.Equal(
            new ManagedBooking(
                appointment.Id,
                bookedTime,
                false,
                true,
                "Åsa O'Neil-Søn",
                "+15550100164",
                null,
                true
            ),
            booking);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("forged-token")]
    public async Task AMissingOrWrongTokenIsNotFound(string? manageToken)
    {
        Appointment appointment = await BookAsync(bookedTime);
        ManageBookingService service = Service();

        await Assert.ThrowsAsync<BookingNotFoundException>(() => service.GetAsync(appointment.Id, manageToken, Cancellation));
        await Assert.ThrowsAsync<BookingNotFoundException>(() => service.CancelAsync(appointment.Id, manageToken, Cancellation));
        await Assert.ThrowsAsync<BookingNotFoundException>(() => service.RescheduleAsync(appointment.Id, manageToken, new RescheduleRequest(newTime), Cancellation));
        Assert.Equal(AppointmentStatus.Accepted, Assert.Single(_square.Bookings).Appointment.Status);
    }

    [Fact]
    public async Task AnotherBookingsTokenIsNotFound()
    {
        Appointment appointment = await BookAsync(bookedTime);
        Appointment otherAppointment = await BookAsync(newTime);

        await Assert.ThrowsAsync<BookingNotFoundException>(() => Service().CancelAsync(appointment.Id, ManageTokens.Signer.Sign(otherAppointment.Id), Cancellation));
    }

    [Fact]
    public async Task ASignedIdSquareDoesntHaveIsNotFound()
    {
        await Assert.ThrowsAsync<BookingNotFoundException>(() => Service().GetAsync("bk_test-gone01", ManageTokens.Signer.Sign("bk_test-gone01"), Cancellation));
    }

    [Fact]
    public async Task CancellingFreesTheTimeAndCanNoLongerChange()
    {
        Appointment appointment = await BookAsync(bookedTime);

        ManagedBooking booking = await Service().CancelAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        Assert.True(booking.IsCancelled);
        Assert.False(booking.CanChange);
        Assert.Equal(AppointmentStatus.CancelledByCustomer, Assert.Single(_square.Bookings).Appointment.Status);
        Assert.Contains(_square.TimeSlots, timeSlot => timeSlot.StartAt == bookedTime);
    }

    [Fact]
    public async Task CancellingAgainReturnsTheCancelledBookingWithoutAskingSquare()
    {
        Appointment appointment = await BookAsync(bookedTime);
        ManageBookingService service = Service();
        ManagedBooking cancelled = await service.CancelAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);
        int cancelledVersion = Assert.Single(_square.Bookings).Appointment.Version;

        ManagedBooking cancelledAgain = await service.CancelAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        Assert.Equal(cancelled, cancelledAgain);
        Assert.Equal(cancelledVersion, Assert.Single(_square.Bookings).Appointment.Version);
    }

    [Fact]
    public async Task ACancelledBookingShowsAsCancelled()
    {
        Appointment appointment = await BookAsync(bookedTime);
        await Service().CancelAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        ManagedBooking booking = await Service().GetAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        Assert.True(booking.IsCancelled);
        Assert.False(booking.CanChange);
    }

    [Fact]
    public async Task ABookingCanChangeUntilItsStartTime()
    {
        Appointment appointment = await BookAsync(bookedTime);
        _time.SetUtcNow(bookedTime - TimeSpan.FromTicks(1));

        ManagedBooking booking = await Service().CancelAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        Assert.True(booking.IsCancelled);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(60 * 24)]
    public async Task AtOrAfterTheStartTimeTheBookingIsStarted(int minutesAfterStart)
    {
        Appointment appointment = await BookAsync(bookedTime);
        _time.SetUtcNow(bookedTime + TimeSpan.FromMinutes(minutesAfterStart));
        ManageBookingService service = Service();

        ManagedBooking booking = await service.GetAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        Assert.False(booking.CanChange);
        Assert.False(booking.IsCancelled);
        await Assert.ThrowsAsync<BookingStartedException>(() => service.CancelAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation));
        await Assert.ThrowsAsync<BookingStartedException>(() => service.RescheduleAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new RescheduleRequest(newTime), Cancellation));
        Assert.Equal(appointment, Assert.Single(_square.Bookings).Appointment);
    }

    [Fact]
    public async Task ReschedulingMovesTheBookingAndFreesTheOldTime()
    {
        Appointment appointment = await BookAsync(bookedTime);

        ManagedBooking booking = await Service().RescheduleAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new RescheduleRequest(newTime), Cancellation);

        Assert.Equal(newTime, booking.StartAt);
        Assert.True(booking.CanChange);
        Assert.Equal(newTime, Assert.Single(_square.Bookings).Appointment.StartAt);
        Assert.Contains(_square.TimeSlots, timeSlot => timeSlot.StartAt == bookedTime);
        Assert.DoesNotContain(_square.TimeSlots, timeSlot => timeSlot.StartAt == newTime);
    }

    [Fact]
    public async Task ReschedulingToTheTimeItAlreadyHasReturnsItWithoutAskingSquare()
    {
        Appointment appointment = await BookAsync(bookedTime);
        ManageBookingService service = Service();
        await service.RescheduleAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new RescheduleRequest(newTime), Cancellation);
        int rescheduledVersion = Assert.Single(_square.Bookings).Appointment.Version;

        ManagedBooking booking = await service.RescheduleAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new RescheduleRequest(newTime), Cancellation);

        Assert.Equal(newTime, booking.StartAt);
        Assert.Equal(rescheduledVersion, Assert.Single(_square.Bookings).Appointment.Version);
    }

    [Fact]
    public async Task ReschedulingToATakenTimeIsSlotUnavailable()
    {
        Appointment appointment = await BookAsync(bookedTime);
        await BookAsync(newTime);

        await Assert.ThrowsAsync<SlotUnavailableException>(
            () => Service().RescheduleAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new RescheduleRequest(newTime), Cancellation));
        Assert.Equal(bookedTime, _square.Bookings[0].Appointment.StartAt);
    }

    [Fact]
    public async Task ReschedulingToAPastTimeIsSlotUnavailable()
    {
        Appointment appointment = await BookAsync(bookedTime);
        DateTimeOffset pastTime = Instant("2026-10-06T15:00:00Z");

        await Assert.ThrowsAsync<SlotUnavailableException>(
            () => Service().RescheduleAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new RescheduleRequest(pastTime), Cancellation));
    }

    [Fact]
    public async Task ACancelledBookingCantBeRescheduled()
    {
        Appointment appointment = await BookAsync(bookedTime);
        ManageBookingService service = Service();
        await service.CancelAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        await Assert.ThrowsAsync<BookingCancelledException>(
            () => service.RescheduleAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new RescheduleRequest(newTime), Cancellation));
    }

    [Fact]
    public async Task TheNoteShownIsOnlyTheCustomersWords()
    {
        Appointment appointment = await BookAsync(bookedTime, "Left side shorter.\nBridge may be backed up.");

        ManagedBooking booking = await Service().GetAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), Cancellation);

        Assert.Equal("Left side shorter.\nBridge may be backed up.", booking.Note);
        Assert.DoesNotContain(Appointment.SiteMarker, booking.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANoteIsSavedChangedAndClearedUntilTheBookingStarts()
    {
        Appointment appointment = await BookAsync(bookedTime);
        ManageBookingService service = Service();
        string token = ManageTokens.Signer.Sign(appointment.Id);

        ManagedBooking saved = await service.UpdateNoteAsync(appointment.Id, token, new NoteRequest("  Quiet please  "), Cancellation);
        ManagedBooking cleared = await service.UpdateNoteAsync(appointment.Id, token, new NoteRequest("   "), Cancellation);

        Assert.Equal("Quiet please", saved.Note);
        Assert.True(saved.CanEditNote);
        Assert.Null(cleared.Note);
    }

    [Fact]
    public async Task SavingTheSameNoteAgainChangesNothing()
    {
        Appointment appointment = await BookAsync(bookedTime, "Quiet please");
        int version = Assert.Single(_square.Bookings).Appointment.Version;

        await Service().UpdateNoteAsync(appointment.Id, ManageTokens.Signer.Sign(appointment.Id), new NoteRequest("Quiet please"), Cancellation);

        Assert.Equal(version, Assert.Single(_square.Bookings).Appointment.Version);
    }

    [Fact]
    public async Task ANoteCantBeChangedOnceTheBookingStartedOrWasCancelledOrMadeElsewhere()
    {
        Appointment appointment = await BookAsync(bookedTime);
        ManageBookingService service = Service();
        string token = ManageTokens.Signer.Sign(appointment.Id);

        _square.Bookings[0] = _square.Bookings[0] with
        {
            Appointment = _square.Bookings[0].Appointment with
            {
                IsMadeOnThisSite = false,
            },
        };
        await Assert.ThrowsAsync<NoteNotEditableException>(() => service.UpdateNoteAsync(appointment.Id, token, new NoteRequest("x"), Cancellation));
        Assert.False((await service.GetAsync(appointment.Id, token, Cancellation)).CanEditNote);

        _time.Advance(TimeSpan.FromDays(2));
        await Assert.ThrowsAsync<BookingStartedException>(() => service.UpdateNoteAsync(appointment.Id, token, new NoteRequest("x"), Cancellation));
    }

    [Fact]
    public async Task ACancelledBookingsNoteCantBeChanged()
    {
        Appointment appointment = await BookAsync(bookedTime);
        ManageBookingService service = Service();
        string token = ManageTokens.Signer.Sign(appointment.Id);
        await service.CancelAsync(appointment.Id, token, Cancellation);

        await Assert.ThrowsAsync<BookingCancelledException>(() => service.UpdateNoteAsync(appointment.Id, token, new NoteRequest("x"), Cancellation));
    }

    private async Task<Appointment> BookAsync(DateTimeOffset startAt, string? customerNote = null) =>
        await _square.CreateBookingAsync(
            "CUSTOMER0TEST0000000000001",
            _square.TimeSlots.Single(timeSlot => timeSlot.StartAt == startAt),
            Guid.NewGuid().ToString(),
            Cancellation,
            customerNote: customerNote);

    private ManageBookingService Service() => new(
        _square,
        new AvailabilityService(
            _square,
            new BookableServiceResolver(_square, Options.Create(new SquareSettings())),
            _time
        ),
        ManageTokens.Signer,
        TextHarness.Disabled(_square, time: _time).Bookings,
        new CustomerDirectory(_square, _time),
        _time
    );

    private static DateTimeOffset Instant(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
}

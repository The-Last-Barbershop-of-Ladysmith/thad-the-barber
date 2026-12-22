using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.AdminBookings.Exceptions;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.Booking.Exceptions;
using ThadTheBarber.Api.Features.Booking.Services;
using ThadTheBarber.Api.Features.TextMessages.Exceptions;
using ThadTheBarber.Api.Square.Configuration;
using ThadTheBarber.Api.Square.Exceptions;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;
using ThadTheBarber.Api.Twilio.Exceptions;

namespace ThadTheBarber.Api.Tests.Features.AdminBookings.Services;

/// <summary>
/// The clock sits at 11:10 shop time (America/New_York) on 2026-10-06, like <c>ManageBookingServiceTests</c>; the fake
/// Square holds made-up customers, two of them with the same name.
/// </summary>
public sealed class AdminBookingsServiceTests
{
    private static readonly DateTimeOffset now = Instant("2026-10-06T15:10:00Z");
    private static readonly DateTimeOffset openTime = Instant("2026-10-07T13:30:00Z");
    private static readonly DateTimeOffset otherOpenTime = Instant("2026-10-08T14:00:00Z");

    private readonly FakeSquareService _square = new();
    private readonly FakeTimeProvider _time = new(now);
    private readonly TextHarness _texts;

    public AdminBookingsServiceTests()
    {
        _texts = TextHarness.Create(_square, time: _time);
        _square.Customers.AddRange(
        [
            new SquareCustomer("C-ALVAREZ-1", "Chris  Alvarez", "+15550100142"),
            new SquareCustomer("C-ALVAREZ-2", "Chris Alvarez", "+15550100147"),
        ]);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static AdminBookingRequest ForCustomer(DateTimeOffset startAt, string customerId = "C-ALVAREZ-2") => new(
        startAt,
        Guid.NewGuid(),
        customerId
    );

    private static AdminBookingRequest ForNewCustomer(DateTimeOffset startAt, string name = "Dev  Raman", string phone = "+15550100150") => new(
        startAt,
        Guid.NewGuid(),
        null,
        new NewCustomerRequest(name, phone)
    );

    [Fact]
    public async Task AnOpenTimeIsBookedForThePickedCustomerAmongTwoWithTheSameName()
    {
        AdminBooking booking = await Service().BookAsync(ForCustomer(openTime), Cancellation);

        FakeBooking held = Assert.Single(_square.Bookings);
        Assert.Equal("C-ALVAREZ-2", held.CustomerId);
        Assert.Equal(openTime, booking.StartAt);
        Assert.Equal(openTime.AddMinutes(30), booking.EndAt);
        Assert.Equal(new AdminCustomer("C-ALVAREZ-2", "Chris Alvarez", "+15550100147"), booking.Customer);
        Assert.True(booking.CanChange);
    }

    [Fact]
    public async Task ANewCustomerIsCreatedWithTheirNameSpacesCollapsedAndBooked()
    {
        _square.CustomerId = null;

        AdminBooking booking = await Service().BookAsync(ForNewCustomer(openTime), Cancellation);

        Assert.Equal(1, _square.CustomersCreated);
        Assert.Equal("Dev Raman", booking.Customer!.Name);
        Assert.Equal("+15550100150", booking.Customer.Phone);
        Assert.Equal(_square.CreatedCustomerId, Assert.Single(_square.Bookings).CustomerId);
    }

    [Fact]
    public async Task ANewCustomerWhosePhoneIsAlreadyACustomerIsBookedUnderThatCustomer()
    {
        _square.Customers.Add(new SquareCustomer("C-RAMAN", "Dev Raman", "5550100150"));

        await Service().BookAsync(ForNewCustomer(openTime, "Devika R.", "+15550100150"), Cancellation);

        Assert.Equal(0, _square.CustomersCreated);
        Assert.Equal("C-RAMAN", Assert.Single(_square.Bookings).CustomerId);
    }

    [Fact]
    public async Task ATakenTimeIsRefusedAndCreatesNoCustomer()
    {
        _square.CustomerId = null;
        _square.Customers.Clear();
        await TakeElsewhereAsync(openTime);

        await Assert.ThrowsAsync<SlotUnavailableException>(() => Service().BookAsync(ForNewCustomer(openTime), Cancellation));

        Assert.Equal(0, _square.CustomersCreated);
        Assert.Single(_square.Bookings);
    }

    [Fact]
    public async Task ARetryAfterALostResponseAnswersWithTheBookingAlreadyMade()
    {
        AdminBookingRequest request = ForCustomer(openTime);
        AdminBookingsService service = Service();
        AdminBooking first = await service.BookAsync(request, Cancellation);

        AdminBooking again = await service.BookAsync(request, Cancellation);

        Assert.Equal(first.Id, again.Id);
        Assert.Single(_square.Bookings);
    }

    [Fact]
    public async Task ACustomerSquareDoesntHaveIsRefused()
    {
        await Assert.ThrowsAsync<CustomerNotFoundException>(() =>
            Service().BookAsync(ForCustomer(openTime, "GONE"), Cancellation));

        Assert.Empty(_square.Bookings);
    }

    [Fact]
    public async Task TheCalendarListsActiveBookingsEarliestFirstWithTheirCustomers()
    {
        AdminBookingsService service = Service();
        await service.BookAsync(ForCustomer(otherOpenTime, "C-ALVAREZ-1"), Cancellation);
        AdminBooking later = await service.BookAsync(ForCustomer(openTime), Cancellation);
        AdminBooking cancelled = await service.BookAsync(ForNewCustomer(Instant("2026-10-06T15:30:00Z")), Cancellation);
        await service.CancelAsync(cancelled.Id, Cancellation);

        List<AdminBooking> bookings = await service.ListAsync(new DateOnly(2026, 10, 6), new DateOnly(2026, 10, 8), Cancellation);

        Assert.Equal([later.StartAt, otherOpenTime], bookings.Select(booking => booking.StartAt));
        Assert.Equal(["C-ALVAREZ-2", "C-ALVAREZ-1"], bookings.Select(booking => booking.Customer!.Id));
    }

    [Fact]
    public async Task TheCalendarListsOnlyTheDaysAskedForOnTheShopsClock()
    {
        AdminBookingsService service = Service();
        await service.BookAsync(ForCustomer(openTime), Cancellation);

        List<AdminBooking> before = await service.ListAsync(new DateOnly(2026, 10, 6), new DateOnly(2026, 10, 6), Cancellation);
        List<AdminBooking> during = await service.ListAsync(new DateOnly(2026, 10, 7), new DateOnly(2026, 10, 7), Cancellation);

        Assert.Empty(before);
        Assert.Single(during);
    }

    [Fact]
    public async Task ABookingWithNoKnownCustomerStillShowsOnTheCalendar()
    {
        _square.Hold(1, AppointmentStatus.Accepted, openTime, "C-DELETED");

        List<AdminBooking> bookings = await Service().ListAsync(new DateOnly(2026, 10, 7), new DateOnly(2026, 10, 7), Cancellation);

        Assert.Null(Assert.Single(bookings).Customer);
    }

    [Fact]
    public async Task ABookingThatHasStartedCantChange()
    {
        _square.Hold(1, AppointmentStatus.Accepted, Instant("2026-10-06T15:00:00Z"), "C-ALVAREZ-1");

        List<AdminBooking> bookings = await Service().ListAsync(new DateOnly(2026, 10, 6), new DateOnly(2026, 10, 6), Cancellation);

        Assert.False(Assert.Single(bookings).CanChange);
    }

    [Fact]
    public async Task MovingTakesTheNewTimeAndFreesTheOld()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);

        AdminBooking moved = await service.MoveAsync(booked.Id, otherOpenTime, Cancellation);

        Assert.Equal(otherOpenTime, moved.StartAt);
        Assert.Equal("C-ALVAREZ-2", moved.Customer!.Id);
        Assert.Contains(_square.TimeSlots, timeSlot => timeSlot.StartAt == openTime);
        Assert.DoesNotContain(_square.TimeSlots, timeSlot => timeSlot.StartAt == otherOpenTime);
    }

    [Fact]
    public async Task MovingToATakenTimeIsRefusedAndKeepsTheBooking()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);
        await TakeElsewhereAsync(otherOpenTime);

        await Assert.ThrowsAsync<SlotUnavailableException>(() => service.MoveAsync(booked.Id, otherOpenTime, Cancellation));

        Assert.Equal(openTime, _square.Bookings[0].Appointment.StartAt);
    }

    [Fact]
    public async Task MovingToTheTimeItAlreadyHasChangesNothing()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);

        AdminBooking same = await service.MoveAsync(booked.Id, openTime, Cancellation);

        Assert.Equal(booked.StartAt, same.StartAt);
        Assert.Equal(0, Assert.Single(_square.Bookings).Appointment.Version);
    }

    [Fact]
    public async Task ACancelledBookingCantMove()
    {
        AdminBookingsService service = Service();
        AdminBooking cancelled = await service.BookAsync(ForCustomer(openTime), Cancellation);
        await service.CancelAsync(cancelled.Id, Cancellation);

        await Assert.ThrowsAsync<BookingCancelledException>(() => service.MoveAsync(cancelled.Id, otherOpenTime, Cancellation));
    }

    [Fact]
    public async Task AStartedBookingCantMove()
    {
        _square.Hold(1, AppointmentStatus.Accepted, Instant("2026-10-06T15:00:00Z"), "C-ALVAREZ-1");

        await Assert.ThrowsAsync<BookingStartedException>(() => Service().MoveAsync(_square.Bookings[0].Appointment.Id, otherOpenTime, Cancellation));
    }

    [Fact]
    public async Task AMissingBookingCantMove() =>
        await Assert.ThrowsAsync<BookingNotFoundException>(() => Service().MoveAsync("bk_nobody", otherOpenTime, Cancellation));

    [Fact]
    public async Task CancellingOpensTheTimeAgain()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);

        await service.CancelAsync(booked.Id, Cancellation);

        Assert.Contains(_square.TimeSlots, timeSlot => timeSlot.StartAt == openTime);
        Assert.True(Assert.Single(_square.Bookings).Appointment.IsCancelled);
    }

    [Fact]
    public async Task CancellingTwiceChangesNothingTheSecondTime()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);
        await service.CancelAsync(booked.Id, Cancellation);

        await service.CancelAsync(booked.Id, Cancellation);

        Assert.Equal(1, Assert.Single(_square.Bookings).Appointment.Version);
    }

    [Fact]
    public async Task ABookingThatHasStartedCantBeCancelled()
    {
        _square.Hold(1, AppointmentStatus.Accepted, Instant("2026-10-06T15:00:00Z"), "C-ALVAREZ-1");

        await Assert.ThrowsAsync<BookingStartedException>(() => Service().CancelAsync(_square.Bookings[0].Appointment.Id, Cancellation));

        Assert.False(_square.Bookings[0].Appointment.IsCancelled);
    }

    [Fact]
    public async Task CancellingAMissingBookingIsNotFound() =>
        await Assert.ThrowsAsync<BookingNotFoundException>(() => Service().CancelAsync("bk_nobody", Cancellation));

    [Fact]
    public async Task SearchingFindsCustomersByNameAndByPhone()
    {
        AdminBookingsService service = Service();

        List<AdminCustomer> byName = await service.SearchCustomersAsync("chris alv", Cancellation);
        List<AdminCustomer> byPhone = await service.SearchCustomersAsync("(555) 010-0147", Cancellation);

        Assert.Equal(2, byName.Count);
        Assert.Equal("C-ALVAREZ-2", Assert.Single(byPhone).Id);
    }

    [Fact]
    public async Task ABookingWithTheTextBoxTickedTextsThePickedCustomerAndSchedulesTheReminder()
    {
        await Service().BookAsync(ForCustomer(openTime) with { HasTextConsent = true }, Cancellation);

        Assert.Equal("+15550100147", Assert.Single(_texts.Twilio.Sent).Phone);
        Assert.Contains("reminders/2026-10-07/", Assert.Single(_texts.Storage.ContentFiles.Keys, name => name.StartsWith("reminders/", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABookingWithTheTextBoxTickedTextsANewCustomersPhone()
    {
        _square.CustomerId = null;

        await Service().BookAsync(ForNewCustomer(openTime) with { HasTextConsent = true }, Cancellation);

        Assert.Equal("+15550100150", Assert.Single(_texts.Twilio.Sent).Phone);
    }

    [Fact]
    public async Task ABookingWithoutTheTextBoxTickedTextsNobody()
    {
        await Service().BookAsync(ForCustomer(openTime), Cancellation);

        Assert.Empty(_texts.Twilio.Sent);
        Assert.Empty(_texts.Storage.ContentFiles);
    }

    [Fact]
    public async Task MovingATextedBookingMovesItsReminderToTheNewDay()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime) with { HasTextConsent = true }, Cancellation);

        await service.MoveAsync(booked.Id, otherOpenTime, Cancellation);

        Assert.DoesNotContain(_texts.Storage.ContentFiles.Keys, name => name.StartsWith("reminders/2026-10-07/", StringComparison.Ordinal));
        Assert.Contains(_texts.Storage.ContentFiles.Keys, name => name.StartsWith("reminders/2026-10-08/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CancellingATextedBookingRemovesItsReminder()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime) with { HasTextConsent = true }, Cancellation);

        await service.CancelAsync(booked.Id, Cancellation);

        Assert.DoesNotContain(_texts.Storage.ContentFiles.Keys, name => name.StartsWith("reminders/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheConfirmationIsTextedEveryTimeItIsAskedFor()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);

        await service.TextConfirmationAsync(booked.Id, Cancellation);
        await service.TextConfirmationAsync(booked.Id, Cancellation);

        Assert.Equal(2, _texts.Twilio.Sent.Count);
        Assert.All(_texts.Twilio.Sent, text => Assert.Equal("+15550100147", text.Phone));
        Assert.Single(_texts.Storage.ContentFiles.Keys, name => name.StartsWith("reminders/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ACancelledBookingCantBeTexted()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);
        await service.CancelAsync(booked.Id, Cancellation);

        await Assert.ThrowsAsync<BookingCancelledException>(() => service.TextConfirmationAsync(booked.Id, Cancellation));
    }

    [Fact]
    public async Task AStartedBookingCantBeTexted()
    {
        _square.Hold(1, AppointmentStatus.Accepted, Instant("2026-10-06T15:00:00Z"), "C-ALVAREZ-1");

        await Assert.ThrowsAsync<BookingStartedException>(() => Service().TextConfirmationAsync(_square.Bookings[0].Appointment.Id, Cancellation));
    }

    [Fact]
    public async Task AMissingBookingCantBeTexted() =>
        await Assert.ThrowsAsync<BookingNotFoundException>(() => Service().TextConfirmationAsync("bk_nobody", Cancellation));

    [Fact]
    public async Task ACustomerWithNoPhoneCantBeTexted()
    {
        _square.Customers.Add(new SquareCustomer("C-NO-PHONE", "Sam Ek", null));
        AdminBooking booked = await Service().BookAsync(ForCustomer(openTime, "C-NO-PHONE"), Cancellation);

        await Assert.ThrowsAsync<CustomerHasNoPhoneException>(() => Service().TextConfirmationAsync(booked.Id, Cancellation));
        Assert.Empty(_texts.Twilio.Sent);
    }

    [Fact]
    public async Task ACustomerWhoRepliedStopCantBeTexted()
    {
        AdminBooking booked = await Service().BookAsync(ForCustomer(openTime), Cancellation);
        _texts.Twilio.Failure = new TwilioRequestFailedException(400, 21610);

        await Assert.ThrowsAsync<CustomerOptedOutException>(() => Service().TextConfirmationAsync(booked.Id, Cancellation));
    }

    [Fact]
    public async Task ATextTwilioDidntAnswerForIsReportedAsMaybeSentAndNotAsFailed()
    {
        AdminBooking booked = await Service().BookAsync(ForCustomer(openTime), Cancellation);
        _texts.Twilio.Failure = new TwilioRequestFailedException(503, 0);

        await Assert.ThrowsAsync<TextUncertainException>(() => Service().TextConfirmationAsync(booked.Id, Cancellation));
    }

    [Fact]
    public async Task WhileTextsAreOffTheConfirmationCantBeTexted()
    {
        TextHarness off = TextHarness.Disabled(_square, time: _time);
        AdminBooking booked = await Service(off).BookAsync(ForCustomer(openTime), Cancellation);

        await Assert.ThrowsAsync<TextsUnavailableException>(() => Service(off).TextConfirmationAsync(booked.Id, Cancellation));
        Assert.Empty(off.Twilio.Sent);
    }

    [Fact]
    public async Task MovingOrCancellingABookingThatWasNeverTextedCreatesNoJobAndSendsNothing()
    {
        AdminBookingsService service = Service();
        AdminBooking booked = await service.BookAsync(ForCustomer(openTime), Cancellation);

        AdminBooking moved = await service.MoveAsync(booked.Id, otherOpenTime, Cancellation);
        await service.CancelAsync(moved.Id, Cancellation);

        Assert.Empty(_texts.Twilio.Sent);
        Assert.Empty(_texts.Storage.ContentFiles);
    }

    [Fact]
    public async Task ATextTwilioCantSendIsUnavailable()
    {
        AdminBooking booked = await Service().BookAsync(ForCustomer(openTime), Cancellation);
        _texts.Twilio.Failure = new TwilioRequestFailedException(400, 30008);

        await Assert.ThrowsAsync<TextsUnavailableException>(() => Service().TextConfirmationAsync(booked.Id, Cancellation));
    }

    private async Task TakeElsewhereAsync(DateTimeOffset startAt) =>
        await _square.CreateBookingAsync(
            "C-ELSEWHERE",
            _square.TimeSlots.Single(timeSlot => timeSlot.StartAt == startAt),
            Guid.NewGuid().ToString(),
            Cancellation);

    private AdminBookingsService Service(TextHarness? texts = null)
    {
        BookableServiceResolver resolver = new(_square, Options.Create(new SquareSettings()));
        return new AdminBookingsService(
            _square,
            new AvailabilityService(_square, resolver, _time),
            resolver,
            new CustomerDirectory(_square, _time),
            (texts ?? _texts).Bookings,
            _time,
            NullLogger<AdminBookingsService>.Instance
        );
    }

    private static DateTimeOffset Instant(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
}

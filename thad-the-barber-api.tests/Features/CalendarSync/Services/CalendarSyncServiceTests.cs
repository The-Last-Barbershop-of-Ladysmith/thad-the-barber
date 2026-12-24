using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.CalendarSync.Configuration;
using ThadTheBarber.Api.Features.CalendarSync.Models;
using ThadTheBarber.Api.Features.CalendarSync.Services;
using ThadTheBarber.Api.Square.Configuration;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.CalendarSync.Services;

/// <summary>Every customer is made up; the fake Square cancels and moves like Square does, and the fake Google keeps events by id.</summary>
public sealed class CalendarSyncServiceTests
{
    private static readonly DateTimeOffset openTime = DateTimeOffset.Parse("2026-10-07T13:30:00Z", CultureInfo.InvariantCulture);
    private static readonly DateTimeOffset otherTime = DateTimeOffset.Parse("2026-10-08T14:00:00Z", CultureInfo.InvariantCulture);

    private readonly FakeSquareService _square = new();
    private readonly FakeGoogleCalendarClient _google = new();
    private readonly FakeLogCollector _logs = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-10-06T15:10:00Z", CultureInfo.InvariantCulture));

    public CalendarSyncServiceTests()
    {
        _square.Customers.Add(new SquareCustomer("C-CHRIS", "Chris  Alvarez", "(555) 010-0147"));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ABookingBecomesOneEventWithFirstNamePhoneServiceAndTime()
    {
        Appointment booking = await BookAsync(openTime);

        await Service().SyncBookingAsync(booking.Id, Cancellation);

        CalendarEvent calendarEvent = Assert.Single(_google.Events.Values);
        Assert.Equal(booking.Id, calendarEvent.SquareBookingId);
        Assert.StartsWith("Chris · ", calendarEvent.Summary, StringComparison.Ordinal);
        Assert.Equal("Phone: +15550100147", calendarEvent.Description);
        Assert.Equal(openTime, calendarEvent.StartAt);
        Assert.Equal(openTime.AddMinutes(30), calendarEvent.EndAt);
    }

    [Fact]
    public async Task TheCustomersNoteIsInTheEventsDescriptionAndFollowsAChangeToIt()
    {
        Appointment booking = await BookAsync(openTime, "Left side shorter.\nBridge may be backed up.");
        CalendarSyncService service = Service();

        await service.SyncBookingAsync(booking.Id, Cancellation);
        Assert.Equal("Phone: +15550100147\nNote: Left side shorter.\nBridge may be backed up.", Assert.Single(_google.Events.Values).Description);

        await _square.UpdateBookingNoteAsync(booking.Id, booking.Version, "Quiet please", Cancellation);
        await service.SyncBookingAsync(booking.Id, Cancellation);

        Assert.Equal("Phone: +15550100147\nNote: Quiet please", Assert.Single(_google.Events.Values).Description);
    }

    [Fact]
    public async Task AReplayedNotificationLeavesOneEvent()
    {
        Appointment booking = await BookAsync(openTime);
        CalendarSyncService service = Service();

        await service.SyncBookingAsync(booking.Id, Cancellation);
        await service.SyncBookingAsync(booking.Id, Cancellation);

        Assert.Single(_google.Events);
    }

    [Fact]
    public async Task AMovedBookingMovesItsEvent()
    {
        Appointment booking = await BookAsync(openTime);
        CalendarSyncService service = Service();
        await service.SyncBookingAsync(booking.Id, Cancellation);
        await _square.RescheduleBookingAsync(booking.Id, booking.Version, otherTime, Cancellation);

        await service.SyncBookingAsync(booking.Id, Cancellation);

        Assert.Equal(otherTime, Assert.Single(_google.Events.Values).StartAt);
    }

    [Fact]
    public async Task ACancelledBookingDeletesItsEvent()
    {
        Appointment booking = await BookAsync(openTime);
        CalendarSyncService service = Service();
        await service.SyncBookingAsync(booking.Id, Cancellation);
        await _square.CancelBookingAsync(booking.Id, booking.Version, Cancellation);

        await service.SyncBookingAsync(booking.Id, Cancellation);

        Assert.Empty(_google.Events);
    }

    [Fact]
    public async Task ATimeOffNeverBecomesAnEvent()
    {
        Appointment timeOff = await _square.CreateBookingAsync(
            "C-TIME-OFF",
            _square.TimeSlots.Single(timeSlot => timeSlot.StartAt == openTime),
            Guid.NewGuid().ToString(),
            Cancellation,
            isTimeOff: true);

        await Service().SyncBookingAsync(timeOff.Id, Cancellation);

        Assert.Empty(_google.Events);
    }

    [Fact]
    public async Task ABookingSquareHasNoLongerDeletesItsEvent()
    {
        await Service().SyncBookingAsync("bk_gone", Cancellation);

        Assert.Equal(1, _google.Deletes);
    }

    [Fact]
    public async Task ABookingWithoutACustomerStillGetsAnEvent()
    {
        _square.Hold(1, AppointmentStatus.Accepted, openTime, "C-DELETED");
        string id = _square.Bookings[0].Appointment.Id;

        await Service().SyncBookingAsync(id, Cancellation);

        Assert.Single(_google.Events);
    }

    [Fact]
    public async Task AGoogleFailureIsLoggedWithoutCustomerDetailsAndDoesNotThrow()
    {
        Appointment booking = await BookAsync(openTime);
        _google.FailureStatus = 503;

        await Service().SyncBookingAsync(booking.Id, Cancellation);

        string log = Assert.Single(_logs.GetSnapshot(), record => record.Level == LogLevel.Error).Message;
        Assert.Contains(booking.Id, log, StringComparison.Ordinal);
        Assert.Contains("503", log, StringComparison.Ordinal);
        Assert.DoesNotContain("Chris", log, StringComparison.Ordinal);
        Assert.DoesNotContain("0147", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingHappensWhileTheCalendarIsNotSetUp()
    {
        Appointment booking = await BookAsync(openTime);

        await Service(isConfigured: false).SyncBookingAsync(booking.Id, Cancellation);

        Assert.Equal(0, _google.Upserts + _google.Deletes);
    }

    private async Task<Appointment> BookAsync(DateTimeOffset startAt, string? customerNote = null) =>
        await _square.CreateBookingAsync(
            "C-CHRIS",
            _square.TimeSlots.Single(timeSlot => timeSlot.StartAt == startAt),
            Guid.NewGuid().ToString(),
            Cancellation,
            customerNote: customerNote);

    private CalendarSyncService Service(bool isConfigured = true)
    {
        GoogleCalendarSettings settings = new();
        if (isConfigured)
        {
            settings = new GoogleCalendarSettings
            {
                CalendarId = "fake-calendar-id",
                ShopAccount = "shop-calendar@example.com",
                ClientId = "id",
                ClientSecret = "secret",
                RefreshToken = "token",
            };
        }

        return new CalendarSyncService(
            _square,
            new BookableServiceResolver(_square, Options.Create(new SquareSettings())),
            new CustomerDirectory(_square, _time),
            _google,
            Options.Create(settings),
            new FakeLogger<CalendarSyncService>(_logs)
        );
    }
}

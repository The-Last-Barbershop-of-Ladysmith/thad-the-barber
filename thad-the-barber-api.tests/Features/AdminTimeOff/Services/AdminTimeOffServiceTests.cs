using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.AdminTimeOff.Exceptions;
using ThadTheBarber.Api.Features.AdminTimeOff.Models;
using ThadTheBarber.Api.Features.AdminTimeOff.Services;
using ThadTheBarber.Api.Features.Booking.Services;
using ThadTheBarber.Api.Square.Configuration;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.AdminTimeOff.Services;

/// <summary>
/// The clock sits at 11:10 shop time (America/New_York) on 2026-10-06; the fake Square offers 30-minute times and every
/// customer is made up. 2026-10-07 09:30 shop time is 13:30Z.
/// </summary>
public sealed class AdminTimeOffServiceTests
{
    private static readonly DateTimeOffset now = Instant("2026-10-06T15:10:00Z");
    private static readonly DateOnly day = new(2026, 10, 7);
    private static readonly string[] quarterHourStarts = ["13:30", "13:45", "14:00", "14:15", "14:30", "14:45"];

    private readonly FakeSquareService _square = new();
    private readonly FakeTimeProvider _time = new(now);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AWholeDayBlocksEveryOpenTimeWithoutACustomerOrAnyText()
    {
        List<DateTimeOffset> openThatDay = OpenTimesOn(day);

        TimeOffOutcome outcome = await Service().BlockAsync(new TimeOffRequest(day, day), Cancellation);

        Assert.NotEmpty(openThatDay);
        Assert.Equal(openThatDay, outcome.Blocked.Select(booking => booking.StartAt));
        Assert.All(outcome.Blocked, booking =>
        {
            Assert.True(booking.IsTimeOff);
            Assert.Null(booking.Customer);
        });
        Assert.All(_square.Bookings, held =>
        {
            Assert.Equal(_square.TimeOffCustomerId, held.CustomerId);
            Assert.True(held.Appointment.IsTimeOff);
        });
        Assert.Equal(0, _square.CustomersCreated);
        Assert.Empty(outcome.Conflicts);
    }

    [Fact]
    public async Task APartOfADayRoundsOutToTheTimesItTouches()
    {
        TimeOffOutcome outcome = await Service().BlockAsync(
            new TimeOffRequest(day, day, new TimeOnly(10, 15), new TimeOnly(10, 45)),
            Cancellation);

        Assert.Equal(
            [Instant("2026-10-07T14:00:00Z"), Instant("2026-10-07T14:30:00Z")],
            outcome.Blocked.Select(booking => booking.StartAt));
    }

    [Fact]
    public async Task ATimeThatEndsExactlyWhereTheSpanStartsIsLeftOpen()
    {
        TimeOffOutcome outcome = await Service().BlockAsync(
            new TimeOffRequest(day, day, new TimeOnly(10, 0), new TimeOnly(10, 30)),
            Cancellation);

        Assert.Equal(Instant("2026-10-07T14:00:00Z"), Assert.Single(outcome.Blocked).StartAt);
    }

    [Fact]
    public async Task SeveralDaysAreBlockedTogether()
    {
        DateOnly nextDay = day.AddDays(1);
        int openOnFirstDay = OpenTimesOn(day).Count;
        int openAcrossBothDays = openOnFirstDay + OpenTimesOn(nextDay).Count;

        TimeOffOutcome outcome = await Service().BlockAsync(new TimeOffRequest(day, nextDay), Cancellation);

        Assert.True(openAcrossBothDays > openOnFirstDay);
        Assert.Equal(openAcrossBothDays, outcome.Blocked.Count);
    }

    [Fact]
    public async Task ACustomersBookingInTheWayBlocksNothingAndIsListedWithTheirName()
    {
        _square.Customers.Add(new SquareCustomer("C-RAMAN", "Dev Raman", "+15550100150"));
        TimeSlot booked = await BookForAsync("C-RAMAN", Instant("2026-10-07T14:30:00Z"));

        TimeOffOutcome outcome = await Service().BlockAsync(new TimeOffRequest(day, day), Cancellation);

        Assert.Empty(outcome.Blocked);
        AdminBooking inTheWay = Assert.Single(outcome.Conflicts);
        Assert.Equal(booked.StartAt, inTheWay.StartAt);
        Assert.Equal("Dev Raman", inTheWay.Customer!.Name);
        Assert.Single(_square.Bookings);
        Assert.Equal(0, _square.TimeOffCustomerLookups);
    }

    [Fact]
    public async Task ABookingOutsideThePartOfTheDayIsNotInTheWay()
    {
        await BookForAsync("C-RAMAN", Instant("2026-10-07T17:00:00Z"));

        TimeOffOutcome outcome = await Service().BlockAsync(
            new TimeOffRequest(day, day, new TimeOnly(9, 0), new TimeOnly(11, 0)),
            Cancellation);

        Assert.Empty(outcome.Conflicts);
        Assert.Equal(4, outcome.Blocked.Count);
    }

    [Fact]
    public async Task ACustomerBookingThatHasAlreadyStartedIsNotInTheWay()
    {
        await BookForAsync("C-RAMAN", Instant("2026-10-07T14:30:00Z"));
        _time.SetUtcNow(Instant("2026-10-07T15:00:00Z"));

        TimeOffOutcome outcome = await Service().BlockAsync(new TimeOffRequest(day, day), Cancellation);

        Assert.Empty(outcome.Conflicts);
    }

    [Fact]
    public async Task ACancelledCustomerBookingIsNotInTheWay()
    {
        await BookForAsync("C-RAMAN", Instant("2026-10-07T14:30:00Z"));
        FakeBooking held = Assert.Single(_square.Bookings);
        await _square.CancelBookingAsync(held.Appointment.Id, held.Appointment.Version, Cancellation);

        TimeOffOutcome outcome = await Service().BlockAsync(new TimeOffRequest(day, day), Cancellation);

        Assert.Empty(outcome.Conflicts);
        Assert.NotEmpty(outcome.Blocked);
    }

    [Fact]
    public async Task BlockingTheSameDayAgainPlacesNothingMore()
    {
        AdminTimeOffService service = Service();
        await service.BlockAsync(new TimeOffRequest(day, day), Cancellation);
        int placed = _square.Bookings.Count;

        TimeOffOutcome again = await service.BlockAsync(new TimeOffRequest(day, day), Cancellation);

        Assert.Empty(again.Blocked);
        Assert.Empty(again.Conflicts);
        Assert.Equal(placed, _square.Bookings.Count);
    }

    [Fact]
    public async Task TimesThatOverlapEachOtherAreNotBothBlocked()
    {
        FakeSquareService square = new()
        {
            TimeSlots =
            [
                .. quarterHourStarts
                    .Select(clock => new FakeSquareService().TimeSlots[0] with { StartAt = Instant($"2026-10-07T{clock}:00Z") }),
            ],
        };

        TimeOffOutcome outcome = await Service(square).BlockAsync(new TimeOffRequest(day, day), Cancellation);

        Assert.Equal(
            [Instant("2026-10-07T13:30:00Z"), Instant("2026-10-07T14:00:00Z"), Instant("2026-10-07T14:30:00Z")],
            outcome.Blocked.Select(booking => booking.StartAt));
    }

    [Fact]
    public async Task ADayOutsideTheBookingWindowHasNothingToBlock()
    {
        DateOnly farAway = new(2027, 6, 1);

        TimeOffOutcome outcome = await Service().BlockAsync(new TimeOffRequest(farAway, farAway), Cancellation);

        Assert.Empty(outcome.Blocked);
        Assert.Empty(outcome.Conflicts);
    }

    [Fact]
    public async Task TheTimeOffCustomerIsLookedUpOnceAcrossRequests()
    {
        AdminTimeOffService service = Service();

        await service.BlockAsync(new TimeOffRequest(day, day), Cancellation);
        await service.BlockAsync(new TimeOffRequest(day.AddDays(1), day.AddDays(1)), Cancellation);

        Assert.Equal(1, _square.TimeOffCustomerLookups);
    }

    [Fact]
    public async Task UnblockingOpensTheTimesAgain()
    {
        AdminTimeOffService service = Service();
        TimeOffOutcome outcome = await service.BlockAsync(new TimeOffRequest(day, day), Cancellation);
        int openBefore = _square.TimeSlots.Count;

        await service.UnblockAsync([.. outcome.Blocked.Select(booking => booking.Id)], Cancellation);

        Assert.Equal(openBefore + outcome.Blocked.Count, _square.TimeSlots.Count);
        Assert.All(_square.Bookings, held => Assert.True(held.Appointment.IsCancelled));
    }

    [Fact]
    public async Task UnblockingTwiceOrAnUnknownIdIsFine()
    {
        AdminTimeOffService service = Service();
        TimeOffOutcome outcome = await service.BlockAsync(new TimeOffRequest(day, day), Cancellation);
        List<string> ids = [.. outcome.Blocked.Select(booking => booking.Id), "bk_made-up-unknown"];

        await service.UnblockAsync(ids, Cancellation);
        await service.UnblockAsync(ids, Cancellation);

        Assert.All(_square.Bookings, held => Assert.True(held.Appointment.IsCancelled));
    }

    [Fact]
    public async Task UnblockingNeverCancelsACustomersBooking()
    {
        AdminTimeOffService service = Service();
        await BookForAsync("C-RAMAN", Instant("2026-10-07T14:30:00Z"));
        TimeOffOutcome outcome = await service.BlockAsync(
            new TimeOffRequest(day, day, new TimeOnly(9, 0), new TimeOnly(10, 0)),
            Cancellation);
        string customerBookingId = _square.Bookings[0].Appointment.Id;

        await Assert.ThrowsAsync<NotTimeOffException>(() =>
            service.UnblockAsync([outcome.Blocked[0].Id, customerBookingId], Cancellation));

        Assert.All(_square.Bookings, held => Assert.False(held.Appointment.IsCancelled));
    }

    [Fact]
    public async Task ABlockThatHasStartedStaysAsItIs()
    {
        AdminTimeOffService service = Service();
        TimeOffOutcome outcome = await service.BlockAsync(
            new TimeOffRequest(day, day, new TimeOnly(9, 0), new TimeOnly(10, 0)),
            Cancellation);
        _time.SetUtcNow(Instant("2026-10-07T13:15:00Z"));

        await service.UnblockAsync([.. outcome.Blocked.Select(booking => booking.Id)], Cancellation);

        Assert.Equal(
            [false, true],
            _square.Bookings.Select(held => held.Appointment.IsCancelled));
    }

    private static DateTimeOffset Instant(string iso) => DateTimeOffset.Parse(iso, System.Globalization.CultureInfo.InvariantCulture);

    private List<DateTimeOffset> OpenTimesOn(DateOnly localDay)
    {
        TimeZoneInfo shopTimeZone = TimeZoneInfo.FindSystemTimeZoneById(_square.ShopDetails.TimeZone);
        return [.. _square.TimeSlots
            .Select(timeSlot => timeSlot.StartAt)
            .Where(startAt => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(startAt, shopTimeZone).DateTime) == localDay)
            .Order()];
    }

    private async Task<TimeSlot> BookForAsync(string customerId, DateTimeOffset startAt)
    {
        TimeSlot timeSlot = _square.TimeSlots.Single(open => open.StartAt == startAt);
        await _square.CreateBookingAsync(customerId, timeSlot, Guid.NewGuid().ToString(), Cancellation);
        return timeSlot;
    }

    private AdminTimeOffService Service(FakeSquareService? square = null)
    {
        FakeSquareService fake = square ?? _square;
        BookableServiceResolver resolver = new(fake, Options.Create(new SquareSettings()));
        return new AdminTimeOffService(
            fake,
            new AvailabilityService(fake, resolver, _time),
            resolver,
            new CustomerDirectory(fake, _time),
            _time,
            NullLogger<AdminTimeOffService>.Instance);
    }
}

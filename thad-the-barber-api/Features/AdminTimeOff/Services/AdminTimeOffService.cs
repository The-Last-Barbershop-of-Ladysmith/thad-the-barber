using System.Security.Cryptography;
using System.Text;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Common.Models;
using ThadTheBarber.Api.Features.AdminBookings.Mappers;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.AdminTimeOff.Exceptions;
using ThadTheBarber.Api.Features.AdminTimeOff.Models;
using ThadTheBarber.Api.Features.Booking.Exceptions;
using ThadTheBarber.Api.Features.Booking.Services;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.AdminTimeOff.Services;

/// <summary>
/// The owner closes days or parts of days (BR-48). Square's API can't block time, so each open time in the span gets a
/// booking for a placeholder customer with no phone or email: Square's calendar, the public site and the Square app all
/// see the time as taken (BR-05), and nothing is ever sent to it. The span is checked first, and any customer's booking
/// in it means nothing is blocked and the bookings are listed. Like the owner's bookings it skips the bot check and the
/// booking limits (BR-13, BR-24). Only booking ids are logged (BR-23).
/// </summary>
public sealed partial class AdminTimeOffService(
    ISquareService square,
    AvailabilityService availability,
    BookableServiceResolver resolver,
    CustomerDirectory customers,
    TimeProvider time,
    ILogger<AdminTimeOffService> logger)
{
    private const int ParallelBookings = 5;

    private string? _timeOffCustomerId;

    /// <summary>
    /// Blocks the open times the span touches, earliest first and never two that overlap. Times already blocked or
    /// booked aren't open, so they are skipped; a time taken meanwhile is 409 <c>slot_unavailable</c>, and sending the
    /// same request again places the rest.
    /// </summary>
    public async Task<TimeOffOutcome> BlockAsync(TimeOffRequest request, CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        TimeZoneInfo shopTimeZone = TimeZoneInfo.FindSystemTimeZoneById(shopDetails.TimeZone);
        TimeSpan serviceDuration = (await resolver.ResolveAsync(cancellationToken)).Duration;
        List<DateTimeRange> windows = ToWindows(request, shopTimeZone);

        List<Appointment> inTheWay = await FindBookingsInTheWayAsync(shopDetails.LocationId, request, shopTimeZone, windows, serviceDuration, cancellationToken);
        if (inTheWay.Count > 0)
        {
            return new TimeOffOutcome([], await ToAdminBookingsAsync(inTheWay, serviceDuration, cancellationToken));
        }

        List<TimeSlot> openTimeSlots = await FindOpenTimeSlotsAsync(request, cancellationToken);
        List<TimeSlot> toBlock = PickTimesToBlock(openTimeSlots, windows, serviceDuration);
        if (toBlock.Count == 0)
        {
            return new TimeOffOutcome([], []);
        }

        string timeOffCustomerId = await GetTimeOffCustomerIdAsync(cancellationToken);
        List<Appointment> blocked = [];
        foreach (TimeSlot[] batch in toBlock.Chunk(ParallelBookings))
        {
            blocked.AddRange(await Task.WhenAll(batch.Select(timeSlot =>
                square.CreateBookingAsync(timeOffCustomerId, timeSlot, ToIdempotencyKey(timeSlot), cancellationToken, isTimeOff: true))));
        }

        LogBlocked(blocked.Count);
        DateTimeOffset now = time.GetUtcNow();

        return new TimeOffOutcome(
            [.. blocked.Select(appointment => appointment.ToAdminBookingDto(null, serviceDuration, now))],
            []
        );
    }

    /// <summary>
    /// Opens the blocked times up again. Every id must be a time off (409 <c>not_time_off</c> otherwise, and nothing
    /// is cancelled, so this can't cancel a customer's booking); ids Square doesn't know, already open or already past
    /// are skipped, so a retry after a lost response is safe.
    /// </summary>
    public async Task UnblockAsync(IReadOnlyCollection<string> bookingIds, CancellationToken cancellationToken)
    {
        List<Appointment> appointments = [];
        foreach (string[] batch in bookingIds.Distinct().Chunk(ParallelBookings))
        {
            Appointment?[] found = await Task.WhenAll(batch.Select(id => square.GetBookingAsync(id, cancellationToken)));
            appointments.AddRange(found.OfType<Appointment>());
        }

        Appointment? notTimeOff = appointments.Find(appointment => !appointment.IsTimeOff);
        if (notTimeOff is not null)
        {
            throw new NotTimeOffException($"Booking {notTimeOff.Id} is a customer's, not time off.");
        }

        DateTimeOffset now = time.GetUtcNow();
        List<Appointment> toOpen = [.. appointments.Where(appointment => appointment.IsUpcomingAt(now))];
        foreach (Appointment[] batch in toOpen.Chunk(ParallelBookings))
        {
            await Task.WhenAll(batch.Select(appointment => square.CancelBookingAsync(appointment.Id, appointment.Version, cancellationToken)));
        }

        LogOpened(toOpen.Count);
    }

    private async Task<List<Appointment>> FindBookingsInTheWayAsync(
        string locationId,
        TimeOffRequest request,
        TimeZoneInfo shopTimeZone,
        List<DateTimeRange> windows,
        TimeSpan serviceDuration,
        CancellationToken cancellationToken)
    {
        DateTimeRange days = shopTimeZone.GetDateRange(request.From, request.To);
        List<Appointment> appointments = await square.ListAppointmentsAsync(locationId, days, cancellationToken);

        return [.. appointments
            .Where(appointment => appointment.IsActive && !appointment.IsTimeOff)
            .Where(appointment => windows.Any(window => Overlaps(window, appointment.StartAt, ToDuration(appointment, serviceDuration))))
            .OrderBy(appointment => appointment.StartAt)];
    }

    private async Task<List<TimeSlot>> FindOpenTimeSlotsAsync(TimeOffRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await availability.GetTimeSlotsAsync(request.From, request.To, cancellationToken);
        }
        catch (OutsideBookingWindowException)
        {
            return [];
        }
    }

    private static List<TimeSlot> PickTimesToBlock(List<TimeSlot> openTimeSlots, List<DateTimeRange> windows, TimeSpan serviceDuration)
    {
        List<TimeSlot> picked = [];
        DateTimeOffset coveredUntil = DateTimeOffset.MinValue;
        foreach (TimeSlot timeSlot in openTimeSlots.OrderBy(timeSlot => timeSlot.StartAt))
        {
            bool isTouchingTheSpan = windows.Any(window => Overlaps(window, timeSlot.StartAt, serviceDuration));
            bool isOverlappingAPickedTime = timeSlot.StartAt < coveredUntil;
            if (!isTouchingTheSpan || isOverlappingAPickedTime)
            {
                continue;
            }

            picked.Add(timeSlot);
            coveredUntil = timeSlot.StartAt + serviceDuration;
        }

        return picked;
    }

    private static List<DateTimeRange> ToWindows(TimeOffRequest request, TimeZoneInfo shopTimeZone)
    {
        List<DateTimeRange> windows = [];
        for (DateOnly day = request.From; day <= request.To; day = day.AddDays(1))
        {
            if (request.StartTime is { } startTime && request.EndTime is { } endTime)
            {
                windows.Add(new DateTimeRange(ToInstant(day, startTime, shopTimeZone), ToInstant(day, endTime, shopTimeZone)));
            }
            else
            {
                windows.Add(shopTimeZone.GetDayRange(day));
            }
        }

        return windows;
    }

    private static DateTimeOffset ToInstant(DateOnly day, TimeOnly timeOfDay, TimeZoneInfo shopTimeZone)
    {
        DateTime local = day.ToDateTime(timeOfDay);
        if (shopTimeZone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, shopTimeZone.GetUtcOffset(local));
    }

    private static bool Overlaps(DateTimeRange window, DateTimeOffset startAt, TimeSpan duration) =>
        startAt < window.End && window.Start < startAt + duration;

    private static TimeSpan ToDuration(Appointment appointment, TimeSpan fallbackDuration)
    {
        if (appointment.DurationMinutes is { } minutes)
        {
            return TimeSpan.FromMinutes(minutes);
        }

        return fallbackDuration;
    }

    private async Task<List<AdminBooking>> ToAdminBookingsAsync(List<Appointment> appointments, TimeSpan serviceDuration, CancellationToken cancellationToken)
    {
        Dictionary<string, SquareCustomer> byId = await customers.GetByIdsAsync(
            [.. appointments.Select(appointment => appointment.CustomerId).OfType<string>()],
            cancellationToken);
        DateTimeOffset now = time.GetUtcNow();

        return [.. appointments.Select(appointment => appointment.ToAdminBookingDto(
            byId.GetValueOrDefault(appointment.CustomerId ?? string.Empty),
            serviceDuration,
            now))];
    }

    private async Task<string> GetTimeOffCustomerIdAsync(CancellationToken cancellationToken)
    {
        if (_timeOffCustomerId is null)
        {
            _timeOffCustomerId = await square.GetTimeOffCustomerIdAsync(cancellationToken);
        }

        return _timeOffCustomerId;
    }

    private static string ToIdempotencyKey(TimeSlot timeSlot) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"time-off|{timeSlot.StartAt:O}")))[..40];

    [LoggerMessage(EventName = "AdminTimeOffBlocked", Level = LogLevel.Information, Message = "AdminTimeOffBlocked {Count}")]
    private partial void LogBlocked(int count);

    [LoggerMessage(EventName = "AdminTimeOffOpened", Level = LogLevel.Information, Message = "AdminTimeOffOpened {Count}")]
    private partial void LogOpened(int count);
}

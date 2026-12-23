using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Common.Models;
using ThadTheBarber.Api.Features.Booking.Exceptions;
using ThadTheBarber.Api.Features.Booking.Models;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.Booking.Services;

/// <summary>
/// Open times for the shop's one service, from Thad's whole Square calendar. Never cached: a time booked anywhere should
/// disappear right away, and <c>CreateBooking</c> re-checks anyway (#27).
/// </summary>
public sealed class AvailabilityService(ISquareService square, BookableServiceResolver resolver, TimeProvider time)
{
    /// <summary>
    /// Square searches at most 32 days at once, so this many whole days fit one call, even across a DST change.
    /// </summary>
    public const int MaxDayCount = 31;

    /// <summary>
    /// The days from <paramref name="firstDay"/> through <paramref name="lastDay"/> (shop timezone) with their open
    /// times, leaving out days with none; at most <see cref="MaxDayCount"/> days. The search starts at now plus the
    /// minimum notice, which also leaves out today's past times.
    /// </summary>
    public async Task<List<AvailableDay>> GetAvailableDaysAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        TimeZoneInfo shopTimeZone = TimeZoneInfo.FindSystemTimeZoneById(shopDetails.TimeZone);
        List<TimeSlot> timeSlots = await GetTimeSlotsAsync(firstDay, lastDay, cancellationToken);

        return timeSlots
            .OrderBy(timeSlot => timeSlot.StartAt)
            .GroupBy(timeSlot => shopTimeZone.ToLocalDate(timeSlot.StartAt))
            .Select(day => new AvailableDay(
                day.Key,
                [.. day.Select(timeSlot => timeSlot.StartAt)]
            ))
            .ToList();
    }

    /// <summary>
    /// The open times themselves, whole (an owner booking one needs the team member and service), for the days from
    /// <paramref name="firstDay"/> through <paramref name="lastDay"/> in the same window and limit as
    /// <see cref="GetAvailableDaysAsync"/>.
    /// </summary>
    public async Task<List<TimeSlot>> GetTimeSlotsAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        BookingProfile bookingProfile = await square.GetBookingProfileAsync(shopDetails.LocationId, cancellationToken);
        TimeZoneInfo shopTimeZone = TimeZoneInfo.FindSystemTimeZoneById(shopDetails.TimeZone);
        DateTimeRange range = shopTimeZone.GetDateRange(firstDay, lastDay);
        DateTimeRange bookingWindow = GetBookingWindow(bookingProfile);

        DateTimeRange searchRange = range.Intersect(bookingWindow)
            ?? throw new OutsideBookingWindowException($"{range} doesn't overlap the booking window {bookingWindow}.");
        BookableService bookableService = await resolver.ResolveAsync(cancellationToken);

        return await square.SearchAvailableTimeSlotsAsync(shopDetails.LocationId, bookableService, searchRange, cancellationToken);
    }

    /// <summary>
    /// Every open time from the start of the booking window through the next <see cref="MaxDayCount"/> days (one Square
    /// search), earliest first; empty when there is none.
    /// </summary>
    public async Task<List<DateTimeOffset>> GetUpcomingTimesAsync(CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        BookingProfile bookingProfile = await square.GetBookingProfileAsync(shopDetails.LocationId, cancellationToken);
        DateTimeRange bookingWindow = GetBookingWindow(bookingProfile);
        DateTimeRange searchRange = new(
            bookingWindow.Start,
            new[] { bookingWindow.End, bookingWindow.Start.AddDays(MaxDayCount) }.Min()
        );
        BookableService bookableService = await resolver.ResolveAsync(cancellationToken);
        List<TimeSlot> timeSlots = await square.SearchAvailableTimeSlotsAsync(shopDetails.LocationId, bookableService, searchRange, cancellationToken);

        return [.. timeSlots.Select(timeSlot => timeSlot.StartAt).Order()];
    }

    /// <summary>
    /// The open time starting exactly at <paramref name="startAt"/>, or null when it's taken or now outside the booking
    /// window (the minimum notice may have passed while the customer filled in the form).
    /// </summary>
    public async Task<TimeSlot?> FindTimeSlotAsync(DateTimeOffset startAt, CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        BookingProfile bookingProfile = await square.GetBookingProfileAsync(shopDetails.LocationId, cancellationToken);
        DateTimeRange startMinute = new(
            startAt,
            startAt + TimeSpan.FromMinutes(1)
        );
        DateTimeRange? searchRange = startMinute.Intersect(GetBookingWindow(bookingProfile));
        if (searchRange is null)
        {
            return null;
        }

        BookableService bookableService = await resolver.ResolveAsync(cancellationToken);
        List<TimeSlot> timeSlots = await square.SearchAvailableTimeSlotsAsync(shopDetails.LocationId, bookableService, searchRange, cancellationToken);

        return timeSlots.FirstOrDefault(timeSlot => timeSlot.StartAt == startAt);
    }

    private DateTimeRange GetBookingWindow(BookingProfile bookingProfile)
    {
        DateTimeOffset now = time.GetUtcNow();
        return new DateTimeRange(
            now + bookingProfile.MinimumNotice,
            now + bookingProfile.MaximumAdvance
        );
    }
}

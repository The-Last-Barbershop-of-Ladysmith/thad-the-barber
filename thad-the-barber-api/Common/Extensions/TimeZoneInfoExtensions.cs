using ThadTheBarber.Api.Common.Models;

namespace ThadTheBarber.Api.Common.Extensions;

/// <summary>
/// Calendar days in a timezone (e.g. the shop's, from <c>TimeZoneInfo.FindSystemTimeZoneById("America/New_York")</c>).
/// Times travel as UTC instants; these answer which local date an instant falls on and which UTC range a local date
/// covers.
/// </summary>
public static class TimeZoneInfoExtensions
{
    public static DateOnly ToLocalDate(this TimeZoneInfo timeZone, DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone).DateTime);

    /// <summary>The day is 23 or 25 hours long when the clocks change.</summary>
    public static DateTimeRange GetDayRange(this TimeZoneInfo timeZone, DateOnly date) =>
        timeZone.GetDateRange(date, date);

    /// <summary>From the start of <paramref name="firstDay"/> to the end of <paramref name="lastDay"/>.</summary>
    public static DateTimeRange GetDateRange(this TimeZoneInfo timeZone, DateOnly firstDay, DateOnly lastDay) => new(
        timeZone.ToInstant(firstDay, TimeOnly.MinValue),
        timeZone.ToInstant(lastDay.AddDays(1), TimeOnly.MinValue)
    );

    /// <summary>
    /// The wall-clock time on <paramref name="date"/>. A time the clocks skip over spring-forward gets the standard
    /// offset, the one before the jump, so it lands an hour later (midnight skipped lands on the jump itself); a time
    /// that happens twice when they fall back gets its first occurrence.
    /// </summary>
    public static DateTimeOffset ToInstant(this TimeZoneInfo timeZone, DateOnly date, TimeOnly timeOfDay)
    {
        DateTime wallClock = date.ToDateTime(timeOfDay);
        TimeSpan offset = timeZone.GetUtcOffset(wallClock);
        if (timeZone.IsInvalidTime(wallClock))
        {
            // .NET answers a skipped time with the offset of the moment it knows, which for a year past the tz data's
            // table can be the one after the jump; the hour before is always a real time on the offset before it.
            offset = timeZone.GetUtcOffset(wallClock.AddHours(-1));
        }
        else if (timeZone.IsAmbiguousTime(wallClock))
        {
            offset = timeZone.GetAmbiguousTimeOffsets(wallClock).Max();
        }

        return new DateTimeOffset(wallClock, offset);
    }
}

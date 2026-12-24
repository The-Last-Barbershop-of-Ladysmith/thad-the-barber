namespace ThadTheBarber.Api.Square.Models;

/// <summary>
/// A Square booking. Rescheduling or cancelling it needs <see cref="Version"/>. <see cref="DurationMinutes"/> adds up
/// its service segments. <see cref="IsMadeOnThisSite"/> is true when it carries <see cref="SiteMarker"/>, which every
/// booking made on this site gets and one made on Square's own booking site or in Square never does.
/// <see cref="IsTimeOff"/> is true for the placeholder booking that blocks a time the owner took off (it carries
/// <see cref="TimeOffMarker"/> instead), which is never a customer's booking. <see cref="CustomerNote"/> is the customer's own
/// text (see <see cref="SiteNote"/>), never the marker, and null when there is none.
/// </summary>
public sealed record Appointment(
    string Id,
    int Version,
    AppointmentStatus Status,
    DateTimeOffset StartAt,
    string? CustomerId = null,
    int? DurationMinutes = null,
    DateTimeOffset? CreatedAt = null,
    bool IsMadeOnThisSite = false,
    bool IsTimeOff = false,
    string? CustomerNote = null
)
{
    public const string SiteMarker = "Booked online";
    public const string TimeOffMarker = "Time off";

    /// <summary>Still holds its time: pending or accepted, not cancelled, declined or a no-show.</summary>
    public bool IsActive => Status is AppointmentStatus.Pending or AppointmentStatus.Accepted;

    /// <summary>Still holds its time and is at <paramref name="startAt"/>, so it hasn't been cancelled or moved.</summary>
    public bool IsHeldAt(DateTimeOffset startAt) => IsActive && StartAt == startAt;

    /// <summary>Still holds a time that hasn't started yet, so it can change and counts toward BR-13's cap.</summary>
    public bool IsUpcomingAt(DateTimeOffset now) => IsActive && now < StartAt;

    public bool IsCancelled => Status is AppointmentStatus.CancelledByCustomer or AppointmentStatus.CancelledBySeller or AppointmentStatus.Declined;
}

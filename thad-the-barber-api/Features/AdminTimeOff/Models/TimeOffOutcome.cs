using ThadTheBarber.Api.Features.AdminBookings.Models;

namespace ThadTheBarber.Api.Features.AdminTimeOff.Models;

/// <summary>
/// What taking time off did. When <see cref="Conflicts"/> is not empty, the customers' bookings in the way, nothing
/// was blocked.
/// </summary>
public sealed record TimeOffOutcome(
    List<AdminBooking> Blocked,
    List<AdminBooking> Conflicts
);

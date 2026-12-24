using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.AdminBookings.Mappers;

public static class AdminBookingMapper
{
    /// <summary>A booking Square holds no length for gets the service's, which the caller passes as <paramref name="fallbackDuration"/>.</summary>
    public static AdminBooking ToAdminBookingDto(this Appointment appointment, SquareCustomer? customer, TimeSpan fallbackDuration, DateTimeOffset now)
    {
        TimeSpan duration = fallbackDuration;
        if (appointment.DurationMinutes is { } minutes)
        {
            duration = TimeSpan.FromMinutes(minutes);
        }

        return new AdminBooking(
            appointment.Id,
            appointment.StartAt,
            appointment.StartAt + duration,
            appointment.IsUpcomingAt(now),
            customer?.ToAdminCustomer(),
            appointment.IsTimeOff,
            appointment.CustomerNote,
            appointment.IsMadeOnThisSite
        );
    }
}

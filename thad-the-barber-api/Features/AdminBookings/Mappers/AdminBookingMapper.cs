using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.AdminBookings.Mappers;

public static class AdminBookingMapper
{
    /// <summary>A booking Square holds no length for gets the service's, which the caller passes as <paramref name="fallbackDuration"/>.</summary>
    public static AdminBooking ToAdminBookingDto(this Appointment appointment, SquareCustomer? customer, TimeSpan fallbackDuration, DateTimeOffset now) =>
        new(
            appointment.Id,
            appointment.StartAt,
            appointment.StartAt + (appointment.DurationMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : fallbackDuration),
            appointment.IsUpcomingAt(now),
            customer?.ToAdminCustomer()
        );
}

using System.Globalization;
using Square;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Square.Mappers;

public static class AppointmentMapper
{
    /// <summary>
    /// A booking is a time off only with the marker <b>and</b> the time-off customer, since a customer can type the marker
    /// into their own note. Pass <paramref name="timeOffCustomerId"/> wherever bookings of every customer can come back.
    /// </summary>
    public static Appointment ToAppointment(this Booking booking, string? timeOffCustomerId = null)
    {
        string status = booking.Status?.Value ?? throw MissingField(booking, "status");
        bool isTimeOff = booking.CustomerNote == Appointment.TimeOffMarker && timeOffCustomerId is not null && booking.CustomerId == timeOffCustomerId;
        string? customerNote = null;
        if (!isTimeOff)
        {
            customerNote = SiteNote.ToCustomerText(booking.CustomerNote);
        }

        return new Appointment(
            booking.Id ?? throw new InvalidOperationException("A Square booking has no id."),
            booking.Version ?? throw MissingField(booking, "version"),
            Enum.Parse<AppointmentStatus>(status.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true),
            ToStartAt(booking),
            booking.CustomerId,
            ToDurationMinutes(booking),
            ToCreatedAt(booking),
            SiteNote.IsSiteNote(booking.CustomerNote),
            isTimeOff,
            customerNote
        );
    }

    /// <summary>The time a booking holds, everything <c>CreateBooking</c> was sent for it except the customer.</summary>
    public static TimeSlot ToTimeSlot(this Booking booking)
    {
        AppointmentSegment appointmentSegment = booking.AppointmentSegments?.FirstOrDefault()
            ?? throw MissingField(booking, "appointment segment");

        return new TimeSlot(
            ToStartAt(booking),
            booking.LocationId ?? throw MissingField(booking, "location"),
            appointmentSegment.TeamMemberId,
            appointmentSegment.ServiceVariationId ?? throw MissingField(booking, "service variation"),
            appointmentSegment.ServiceVariationVersion ?? throw MissingField(booking, "service variation version")
        );
    }

    private static int? ToDurationMinutes(Booking booking)
    {
        List<int> durations = [.. (booking.AppointmentSegments ?? []).Select(segment => segment.DurationMinutes).OfType<int>()];
        if (durations.Count == 0)
        {
            return null;
        }

        return durations.Sum();
    }

    private static DateTimeOffset? ToCreatedAt(Booking booking)
    {
        if (booking.CreatedAt is null)
        {
            return null;
        }

        return DateTimeOffset.Parse(booking.CreatedAt, CultureInfo.InvariantCulture).ToUniversalTime();
    }

    private static DateTimeOffset ToStartAt(Booking booking) =>
        DateTimeOffset.Parse(
            booking.StartAt ?? throw MissingField(booking, "start time"),
            CultureInfo.InvariantCulture).ToUniversalTime();

    private static InvalidOperationException MissingField(Booking booking, string field) => new($"Square booking {booking.Id} has no {field}.");
}

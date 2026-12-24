using ThadTheBarber.Api.Common.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Square.Services;

/// <summary>Every call to Square's API goes through this service (M2 adds location, catalog, availability and bookings).</summary>
public interface ISquareService
{
    /// <summary>Whether Square answers and accepts our token. Used by <see cref="Features.Health.Checks.SquareHealthCheck"/>.</summary>
    Task<SquareConnection> CheckConnectionAsync(CancellationToken cancellationToken);

    Task<ShopDetails> GetShopDetailsAsync(CancellationToken cancellationToken);

    Task<BookingProfile> GetBookingProfileAsync(string locationId, CancellationToken cancellationToken);

    /// <summary>Every catalog service variation open for online booking. <see cref="BookableServiceResolver"/> picks the shop's one.</summary>
    Task<List<BookableService>> GetBookableServicesAsync(CancellationToken cancellationToken);

    Task<List<TimeSlot>> SearchAvailableTimeSlotsAsync(string locationId, BookableService bookableService, DateTimeRange dateTimeRange, CancellationToken cancellationToken);

    /// <summary>Every Square customer with this E.164 phone, oldest first; Square can hold duplicates.</summary>
    Task<List<string>> FindCustomerIdsAsync(string phone, CancellationToken cancellationToken);

    Task<string> CreateCustomerAsync(string name, string phone, string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>The placeholder customer whose bookings block time off, made on first use. It has no phone or email, so Square never contacts it.</summary>
    Task<string> GetTimeOffCustomerIdAsync(CancellationToken cancellationToken);

    /// <summary>A time-off booking carries <see cref="Appointment.TimeOffMarker"/> in place of the site marker; any other carries the marker and the customer's <paramref name="customerNote"/> (see <see cref="SiteNote"/>).</summary>
    Task<Appointment> CreateBookingAsync(string customerId, TimeSlot timeSlot, string idempotencyKey, CancellationToken cancellationToken, bool isTimeOff = false, string? customerNote = null);

    /// <summary>The time slot held by the customer's pending or accepted booking starting at <paramref name="startAt"/>, if any.</summary>
    Task<TimeSlot?> FindBookedTimeSlotAsync(string locationId, string customerId, DateTimeOffset startAt, CancellationToken cancellationToken);

    /// <summary>The customer's bookings at the location starting within <paramref name="dateTimeRange"/>, whatever their status.</summary>
    Task<List<Appointment>> ListCustomerAppointmentsAsync(string locationId, string customerId, DateTimeRange dateTimeRange, CancellationToken cancellationToken);

    /// <summary>Every booking at the location starting within <paramref name="dateTimeRange"/>, whatever its customer or status.</summary>
    Task<List<Appointment>> ListAppointmentsAsync(string locationId, DateTimeRange dateTimeRange, CancellationToken cancellationToken);

    /// <summary>Every customer in Square. Square can't search customers by name, so name matching reads them all.</summary>
    Task<List<SquareCustomer>> ListCustomersAsync(CancellationToken cancellationToken);

    /// <summary>The booking with this id, or null when Square has none.</summary>
    Task<Appointment?> GetBookingAsync(string bookingId, CancellationToken cancellationToken);

    Task<Appointment> CancelBookingAsync(string bookingId, int bookingVersion, CancellationToken cancellationToken);

    Task<Appointment> RescheduleBookingAsync(string bookingId, int bookingVersion, DateTimeOffset newStartAt, CancellationToken cancellationToken);

    /// <summary>Replaces the customer's text on a booking made on this site, keeping the marker as its first line. Null or blank clears the text.</summary>
    Task<Appointment> UpdateBookingNoteAsync(string bookingId, int bookingVersion, string? customerNote, CancellationToken cancellationToken);
}

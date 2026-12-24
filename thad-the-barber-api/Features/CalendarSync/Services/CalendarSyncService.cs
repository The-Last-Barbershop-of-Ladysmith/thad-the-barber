using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.CalendarSync.Configuration;
using ThadTheBarber.Api.Features.CalendarSync.Exceptions;
using ThadTheBarber.Api.Features.CalendarSync.Models;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.CalendarSync.Services;

/// <summary>
/// Keeps the shop's Google calendar in step with Square, one way (#362): a booking that holds a time becomes one event
/// (first name, phone, the customer's note if any, service and time), a moved one moves it, a cancelled or missing one deletes it. The booking is
/// read from Square each time rather than trusted from the webhook, so a replayed or reordered notification still ends
/// with the right event. A failure never reaches the caller: it is a telemetry error with the booking id and the HTTP
/// status, never a customer's details (BR-23), and the webhook still answers 200.
/// </summary>
public sealed partial class CalendarSyncService(
    ISquareService square,
    BookableServiceResolver resolver,
    CustomerDirectory customers,
    IGoogleCalendarClient google,
    IOptions<GoogleCalendarSettings> settings,
    ILogger<CalendarSyncService> logger)
{
    public async Task SyncBookingAsync(string squareBookingId, CancellationToken cancellationToken)
    {
        if (!settings.Value.IsConfigured)
        {
            return;
        }

        try
        {
            await SyncAsync(squareBookingId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(squareBookingId, exception.GetType().Name, (exception as GoogleCalendarRequestFailedException)?.StatusCode);
        }
    }

    private async Task SyncAsync(string squareBookingId, CancellationToken cancellationToken)
    {
        string eventId = CalendarEventIds.ForBooking(squareBookingId);
        Appointment? appointment = await square.GetBookingAsync(squareBookingId, cancellationToken);
        if (appointment is null || !appointment.IsActive || appointment.IsTimeOff)
        {
            await google.DeleteEventAsync(eventId, cancellationToken);
            return;
        }

        BookableService service = await resolver.ResolveAsync(cancellationToken);
        string description = "No customer";
        string firstName = "Booking";
        if (appointment.CustomerId is not null)
        {
            Dictionary<string, SquareCustomer> found = await customers.GetByIdsAsync([appointment.CustomerId], cancellationToken);
            if (found.TryGetValue(appointment.CustomerId, out SquareCustomer? customer))
            {
                firstName = customer.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? firstName;
                description = $"Phone: {PhoneNumbers.ToE164(customer.Phone) ?? customer.Phone ?? "none"}";
            }
        }

        if (appointment.CustomerNote is { } customerNote)
        {
            description = $"{description}\nNote: {customerNote}";
        }

        TimeSpan duration = service.Duration;
        if (appointment.DurationMinutes is { } minutes)
        {
            duration = TimeSpan.FromMinutes(minutes);
        }

        await google.UpsertEventAsync(
            new CalendarEvent(
                eventId,
                appointment.Id,
                $"{firstName} · {service.Name}",
                description,
                appointment.StartAt,
                appointment.StartAt + duration
            ),
            cancellationToken);
    }

    [LoggerMessage(EventName = "CalendarSyncFailed", Level = LogLevel.Error, Message = "The calendar sync for booking {BookingId} failed: {FailureType}, status {Status}.")]
    private partial void LogFailed(string bookingId, string failureType, int? status);
}

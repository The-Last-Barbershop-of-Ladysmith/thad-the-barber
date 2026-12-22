using System.Security.Cryptography;
using System.Text;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.AdminBookings.Exceptions;
using ThadTheBarber.Api.Features.AdminBookings.Mappers;
using ThadTheBarber.Api.Common.Models;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Features.Booking.Exceptions;
using ThadTheBarber.Api.Features.Booking.Services;
using ThadTheBarber.Api.Features.TextMessages.Services;
using ThadTheBarber.Api.Square.Exceptions;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.AdminBookings.Services;

/// <summary>
/// The signed-in owner's view of every booking, and his own booking, moving and cancelling (BR-47). Open times are the
/// public site's (<see cref="AvailabilityService"/>: the same hours and the same Square calendar, no override) and a
/// time taken meanwhile is 409 <c>slot_unavailable</c>, as for a customer (BR-10). Neither the bot check (BR-24) nor the
/// per-phone and per-IP limits (BR-13) apply, because the caller is the owner. The customer is never texted about what
/// happens here unless the owner says the customer asked for it, by ticking the box when booking or pressing Send confirmation text (BR-25). Names and phones are returned to the
/// owner (the BR-20 exception) but never logged (BR-23): logs carry booking ids only.
/// </summary>
public sealed partial class AdminBookingsService(
    ISquareService square,
    AvailabilityService availability,
    BookableServiceResolver resolver,
    CustomerDirectory customers,
    BookingTextService bookingTexts,
    TimeProvider time,
    ILogger<AdminBookingsService> logger)
{
    public async Task<List<AdminBooking>> ListAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        TimeZoneInfo shopTimeZone = TimeZoneInfo.FindSystemTimeZoneById(shopDetails.TimeZone);
        DateTimeRange range = shopTimeZone.GetDateRange(firstDay, lastDay);
        List<Appointment> appointments = [.. (await square.ListAppointmentsAsync(shopDetails.LocationId, range, cancellationToken))
            .Where(appointment => appointment.IsActive)
            .OrderBy(appointment => appointment.StartAt)];
        Dictionary<string, SquareCustomer> byId = await customers.GetByIdsAsync(
            [.. appointments.Where(appointment => !appointment.IsTimeOff).Select(appointment => appointment.CustomerId).OfType<string>()],
            cancellationToken);
        TimeSpan fallbackDuration = await GetServiceDurationAsync(cancellationToken);
        DateTimeOffset now = time.GetUtcNow();

        return [.. appointments.Select(appointment => appointment.ToAdminBookingDto(
            byId.GetValueOrDefault(appointment.CustomerId ?? string.Empty),
            fallbackDuration,
            now))];
    }

    public async Task<List<AdminCustomer>> SearchCustomersAsync(string? query, CancellationToken cancellationToken) =>
        CustomerMatcher.Find(await customers.GetAllAsync(cancellationToken), query);

    /// <summary>
    /// Books the time for the picked or new customer. The time is checked first, so a taken one creates no customer; a new
    /// customer's phone is matched to the customer who has it before one is created (BR-21), and the customer's key is made
    /// from the name and phone, so a retry after a lost response never creates a second. A booking this attempt already
    /// made, whose response was lost, is answered again like the public path does.
    /// </summary>
    public async Task<AdminBooking> BookAsync(AdminBookingRequest request, CancellationToken cancellationToken)
    {
        SquareCustomer? customer = null;
        if (request.CustomerId is not null)
        {
            customer = await customers.GetByIdAsync(request.CustomerId, cancellationToken);
        }

        string? customerId = customer?.Id
            ?? (await square.FindCustomerIdsAsync(request.NewCustomer!.Phone, cancellationToken)).FirstOrDefault();

        TimeSlot timeSlot = await availability.FindTimeSlotAsync(request.StartAt, cancellationToken)
            ?? await FindHeldTimeSlotAsync(customerId, request.StartAt, cancellationToken)
            ?? throw new SlotUnavailableException("The time is taken or outside the booking window.");
        if (customerId is null)
        {
            NewCustomerRequest newCustomer = request.NewCustomer!;
            customerId = await square.CreateCustomerAsync(CustomerNames.Collapse(newCustomer.Name), newCustomer.Phone, ToCustomerKey(newCustomer), cancellationToken);
            customers.Forget();
        }

        Appointment appointment = await square.CreateBookingAsync(customerId, timeSlot, request.IdempotencyKey.ToString(), cancellationToken);
        LogCreated(appointment.Id);

        string? phone = request.NewCustomer?.Phone ?? PhoneNumbers.ToE164(customer?.Phone);
        if (request.HasTextConsent && phone is not null)
        {
            await bookingTexts.AfterBookedAsync(appointment, phone, cancellationToken);
        }

        return await ToAdminBookingAsync(appointment with { CustomerId = customerId }, cancellationToken);
    }

    /// <summary>
    /// Moves the booking to another open time; 404 <c>booking_not_found</c>, 409 <c>booking_cancelled</c>, <c>booking_started</c>
    /// once its start has passed (BR-07 holds for the owner too: nothing in the past moves), or <c>slot_unavailable</c>.
    /// Moving to the time it already has changes nothing.
    /// </summary>
    public async Task<AdminBooking> MoveAsync(string bookingId, DateTimeOffset newStartAt, CancellationToken cancellationToken)
    {
        Appointment appointment = await FindAsync(bookingId, cancellationToken);
        if (appointment.IsCancelled)
        {
            throw new BookingCancelledException($"Booking {bookingId} is {appointment.Status}.");
        }

        if (!appointment.IsUpcomingAt(time.GetUtcNow()))
        {
            throw new BookingStartedException($"Booking {bookingId} started at {appointment.StartAt:O} and is {appointment.Status}.");
        }

        if (appointment.StartAt == newStartAt)
        {
            return await ToAdminBookingAsync(appointment, cancellationToken);
        }

        TimeSlot openTimeSlot = await availability.FindTimeSlotAsync(newStartAt, cancellationToken)
            ?? throw new SlotUnavailableException("The new time is taken or outside the booking window.");
        Appointment moved = await square.RescheduleBookingAsync(appointment.Id, appointment.Version, openTimeSlot.StartAt, cancellationToken);
        LogMoved(moved.Id);
        await bookingTexts.AfterRescheduledAsync(appointment, moved, cancellationToken);

        return await ToAdminBookingAsync(moved with { CustomerId = appointment.CustomerId }, cancellationToken);
    }

    /// <summary>
    /// Cancels the booking; 404 <c>booking_not_found</c>, or 409 <c>booking_started</c> once its start has passed (nothing
    /// in the past changes, like <see cref="MoveAsync"/>). It answers as if done when it already was cancelled, so a retry
    /// after a lost response is safe.
    /// </summary>
    public async Task CancelAsync(string bookingId, CancellationToken cancellationToken)
    {
        Appointment appointment = await FindAsync(bookingId, cancellationToken);
        if (appointment.IsCancelled)
        {
            return;
        }

        if (!appointment.IsUpcomingAt(time.GetUtcNow()))
        {
            throw new BookingStartedException($"Booking {bookingId} started at {appointment.StartAt:O} and is {appointment.Status}.");
        }

        await square.CancelBookingAsync(appointment.Id, appointment.Version, cancellationToken);
        LogCancelled(appointment.Id);
        await bookingTexts.AfterCancelledAsync(appointment, cancellationToken);
    }

    /// <summary>
    /// Texts the booking's customer its confirmation, again if one already went; 404 <c>booking_not_found</c>, 409
    /// <c>booking_cancelled</c>, <c>booking_started</c>, <c>customer_has_no_phone</c> or <c>customer_opted_out</c>, 503
    /// <c>texts_unavailable</c> when the text couldn't go, and 504 <c>text_uncertain</c> when it may have.
    /// </summary>
    public async Task TextConfirmationAsync(string bookingId, CancellationToken cancellationToken)
    {
        Appointment appointment = await FindAsync(bookingId, cancellationToken);
        if (appointment.IsCancelled)
        {
            throw new BookingCancelledException($"Booking {bookingId} is {appointment.Status}.");
        }

        if (!appointment.IsUpcomingAt(time.GetUtcNow()))
        {
            throw new BookingStartedException($"Booking {bookingId} started at {appointment.StartAt:O} and is {appointment.Status}.");
        }

        SquareCustomer? customer = null;
        if (appointment.CustomerId is not null)
        {
            customer = (await customers.GetByIdsAsync([appointment.CustomerId], cancellationToken)).GetValueOrDefault(appointment.CustomerId);
        }

        string phone = PhoneNumbers.ToE164(customer?.Phone)
            ?? throw new CustomerHasNoPhoneException($"The customer of booking {bookingId} has no phone to text.");
        await bookingTexts.SendConfirmationAsync(appointment, phone, cancellationToken);
    }

    private async Task<Appointment> FindAsync(string bookingId, CancellationToken cancellationToken) =>
        await square.GetBookingAsync(bookingId, cancellationToken)
            ?? throw new BookingNotFoundException($"Square has no booking {bookingId}.");

    private async Task<TimeSlot?> FindHeldTimeSlotAsync(string? customerId, DateTimeOffset startAt, CancellationToken cancellationToken)
    {
        if (customerId is null)
        {
            return null;
        }

        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        return await square.FindBookedTimeSlotAsync(shopDetails.LocationId, customerId, startAt, cancellationToken);
    }

    private async Task<AdminBooking> ToAdminBookingAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        SquareCustomer? customer = null;
        if (appointment.CustomerId is not null)
        {
            customer = (await customers.GetByIdsAsync([appointment.CustomerId], cancellationToken)).GetValueOrDefault(appointment.CustomerId);
        }

        return appointment.ToAdminBookingDto(customer, await GetServiceDurationAsync(cancellationToken), time.GetUtcNow());
    }

    private async Task<TimeSpan> GetServiceDurationAsync(CancellationToken cancellationToken) =>
        (await resolver.ResolveAsync(cancellationToken)).Duration;

    private static string ToCustomerKey(NewCustomerRequest newCustomer)
    {
        string identity = $"{CustomerNames.Fold(newCustomer.Name)}|{newCustomer.Phone}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..40];
    }

    [LoggerMessage(EventName = "AdminBookingCreated", Level = LogLevel.Information, Message = "AdminBookingCreated {BookingId}")]
    private partial void LogCreated(string bookingId);

    [LoggerMessage(EventName = "AdminBookingMoved", Level = LogLevel.Information, Message = "AdminBookingMoved {BookingId}")]
    private partial void LogMoved(string bookingId);

    [LoggerMessage(EventName = "AdminBookingCancelled", Level = LogLevel.Information, Message = "AdminBookingCancelled {BookingId}")]
    private partial void LogCancelled(string bookingId);
}

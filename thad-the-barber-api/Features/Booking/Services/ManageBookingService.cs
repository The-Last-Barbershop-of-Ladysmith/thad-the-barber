using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.Booking.Exceptions;
using ThadTheBarber.Api.Features.Booking.Mappers;
using ThadTheBarber.Api.Features.Booking.Models;
using ThadTheBarber.Api.Features.TextMessages.Services;
using ThadTheBarber.Api.Square.Exceptions;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.Booking.Services;

/// <summary>
/// Views, cancels and reschedules one booking through its manage link (BR-08), until its start time (BR-07). The
/// token is checked before Square is called, so a wrong one costs no Square request. Repeating a cancel or reschedule
/// that already happened returns the booking as it is, so a retry after a lost response is safe.
/// </summary>
public sealed class ManageBookingService(
    ISquareService square,
    AvailabilityService availability,
    ManageTokenSigner manageTokens,
    BookingTextService bookingTexts,
    CustomerDirectory customers,
    TimeProvider time)
{
    public async Task<ManagedBooking> GetAsync(string bookingId, string? manageToken, CancellationToken cancellationToken)
    {
        Appointment appointment = await FindAsync(bookingId, manageToken, cancellationToken);
        return await ToManagedBookingAsync(appointment, cancellationToken);
    }

    public async Task<ManagedBooking> CancelAsync(string bookingId, string? manageToken, CancellationToken cancellationToken)
    {
        Appointment appointment = await FindAsync(bookingId, manageToken, cancellationToken);
        if (appointment.IsCancelled)
        {
            return await ToManagedBookingAsync(appointment, cancellationToken);
        }

        EnsureNotStarted(appointment);
        Appointment cancelled = await square.CancelBookingAsync(appointment.Id, appointment.Version, cancellationToken);
        await bookingTexts.AfterCancelledAsync(appointment, cancellationToken);

        return await ToManagedBookingAsync(cancelled, cancellationToken);
    }

    public async Task<ManagedBooking> RescheduleAsync(string bookingId, string? manageToken, RescheduleRequest request, CancellationToken cancellationToken)
    {
        Appointment appointment = await FindAsync(bookingId, manageToken, cancellationToken);
        if (appointment.IsCancelled)
        {
            throw new BookingCancelledException($"Booking {bookingId} is {appointment.Status}.");
        }

        EnsureNotStarted(appointment);
        if (appointment.StartAt == request.StartAt)
        {
            return await ToManagedBookingAsync(appointment, cancellationToken);
        }

        TimeSlot openTimeSlot = await availability.FindTimeSlotAsync(request.StartAt, cancellationToken)
            ?? throw new SlotUnavailableException("The new time is taken or outside the booking window.");
        Appointment rescheduled = await square.RescheduleBookingAsync(appointment.Id, appointment.Version, openTimeSlot.StartAt, cancellationToken);
        await bookingTexts.AfterRescheduledAsync(appointment, rescheduled, cancellationToken);

        return await ToManagedBookingAsync(rescheduled, cancellationToken);
    }

    /// <summary>
    /// Saves the customer's note on a booking made on this site until it starts: 409 <c>note_not_editable</c> for one made
    /// elsewhere, <c>booking_started</c> and <c>booking_cancelled</c> as for a move. The same note again changes nothing.
    /// </summary>
    public async Task<ManagedBooking> UpdateNoteAsync(string bookingId, string? manageToken, NoteRequest request, CancellationToken cancellationToken)
    {
        Appointment appointment = await FindAsync(bookingId, manageToken, cancellationToken);
        if (appointment.IsCancelled)
        {
            throw new BookingCancelledException($"Booking {bookingId} is {appointment.Status}.");
        }

        EnsureNotStarted(appointment);
        if (!appointment.IsMadeOnThisSite)
        {
            throw new NoteNotEditableException($"Booking {bookingId} wasn't made on this site.");
        }

        if (appointment.CustomerNote == SiteNote.Clean(request.Note))
        {
            return await ToManagedBookingAsync(appointment, cancellationToken);
        }

        Appointment updated = await square.UpdateBookingNoteAsync(appointment.Id, appointment.Version, request.Note, cancellationToken);

        return await ToManagedBookingAsync(updated, cancellationToken);
    }

    private async Task<Appointment> FindAsync(string bookingId, string? manageToken, CancellationToken cancellationToken)
    {
        if (!manageTokens.IsValid(bookingId, manageToken))
        {
            throw new BookingNotFoundException($"The manage token for booking {bookingId} is missing or wrong.");
        }

        return await square.GetBookingAsync(bookingId, cancellationToken)
            ?? throw new BookingNotFoundException($"Square has no booking {bookingId}.");
    }

    private void EnsureNotStarted(Appointment appointment)
    {
        if (!CanChange(appointment))
        {
            throw new BookingStartedException($"Booking {appointment.Id} started at {appointment.StartAt:O} and is {appointment.Status}.");
        }
    }

    private async Task<ManagedBooking> ToManagedBookingAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        SquareCustomer? customer = null;
        if (appointment.CustomerId is { } customerId)
        {
            customer = (await customers.GetByIdsAsync([customerId], cancellationToken)).GetValueOrDefault(customerId);
        }

        return appointment.ToManagedBookingDto(CanChange(appointment), customer);
    }

    private bool CanChange(Appointment appointment) =>
        appointment.IsUpcomingAt(time.GetUtcNow());
}

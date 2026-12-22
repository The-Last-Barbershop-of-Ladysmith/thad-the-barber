using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Features.TextMessages.Exceptions;
using ThadTheBarber.Api.Features.TextMessages.Models;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>
/// What a booking sets off: its confirmation text with the manage link, and its reminder job. Every method catches and
/// logs its own failures, because the booking itself has already been made and a text that fails never undoes it.
/// </summary>
public sealed partial class BookingTextService(
    ISquareService square,
    TextMessageSender sender,
    ReminderService reminders,
    CustomerDirectory customers,
    IOptions<TextMessagesSettings> settings,
    ILogger<BookingTextService> logger)
{
    public async Task AfterBookedAsync(Appointment appointment, string phone, CancellationToken cancellationToken)
    {
        if (!settings.Value.IsEnabled)
        {
            return;
        }

        try
        {
            ShopDetails shop = await square.GetShopDetailsAsync(cancellationToken);
            TimeZoneInfo zone = shop.GetTimeZone();
            string body = BookingTextMessages.Confirmation(shop.Name, zone, appointment.StartAt, reminders.ManageLink(appointment.Id));
            await sender.SendOnceAsync(TextKind.Confirmation, TextBlobNames.Confirmation(appointment.Id), appointment.Id, phone, body, cancellationToken);
            await reminders.ScheduleAsync(appointment, phone, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotHandled(logger, exception, "booked");
        }
    }

    /// <summary>
    /// A booking Square's notification names that wasn't made on this site gets the texts too, so the customer isn't left
    /// with none now that Square's own are off. The confirmation and the reminder job are made once per booking, so Square
    /// repeating a notification, or sending an update for the same booking, texts nobody twice. A booking made before
    /// <see cref="TextMessagesSettings.SquareSiteTextsFrom"/>, or one whose customer has no phone, gets none. A text Twilio
    /// refuses is not retried, since Square isn't told to resend.
    /// </summary>
    public async Task AfterSquareNotificationAsync(string bookingId, CancellationToken cancellationToken)
    {
        DateTimeOffset? textsFrom = settings.Value.SquareSiteTextsFrom;
        if (!settings.Value.IsEnabled || textsFrom is null)
        {
            return;
        }

        try
        {
            Appointment? appointment = await square.GetBookingAsync(bookingId, cancellationToken);
            bool isTextableSquareBooking = appointment is { IsMadeOnThisSite: false, IsTimeOff: false, IsActive: true, CustomerId: not null };
            bool isMadeAfterTheCutoff = appointment?.CreatedAt >= textsFrom;
            if (appointment?.CustomerId is not { } customerId || !isTextableSquareBooking || !isMadeAfterTheCutoff)
            {
                return;
            }

            string? e164Phone = PhoneNumbers.ToE164((await customers.GetByIdsAsync([customerId], cancellationToken)).GetValueOrDefault(customerId)?.Phone);
            if (e164Phone is null)
            {
                LogNoPhone(logger, bookingId);
                return;
            }

            await AfterBookedAsync(appointment, e164Phone, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotHandled(logger, exception, "made on Square");
        }
    }

    /// <summary>
    /// The confirmation again, on the owner's asking: it is sent every time, whether or not one went before, and a text
    /// that can't go is an exception for him to see, unlike <see cref="AfterBookedAsync"/>, which the booking never waits on.
    /// The booking's reminder is made if it has none.
    /// </summary>
    public async Task SendConfirmationAsync(Appointment appointment, string phone, CancellationToken cancellationToken)
    {
        ShopDetails shop = await square.GetShopDetailsAsync(cancellationToken);
        string body = BookingTextMessages.Confirmation(shop.Name, shop.GetTimeZone(), appointment.StartAt, reminders.ManageLink(appointment.Id));
        SendAttempt attempt = await sender.TrySendAsync(TextKind.Confirmation, appointment.Id, phone, body, cancellationToken);
        switch (attempt.Outcome)
        {
            case SendOutcome.OptedOut:
                throw new CustomerOptedOutException($"The customer of booking {appointment.Id} replied STOP.");
            case SendOutcome.Uncertain:
                throw new TextUncertainException($"Twilio didn't answer for the confirmation text of booking {appointment.Id}.");
            case not SendOutcome.Sent:
                throw new TextsUnavailableException($"The confirmation text for booking {appointment.Id} ended {attempt.Outcome}.");
        }

        await reminders.ScheduleAsync(appointment, phone, cancellationToken);
    }

    public async Task AfterCancelledAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        if (!settings.Value.IsEnabled)
        {
            return;
        }

        try
        {
            await reminders.CancelAsync(appointment, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotHandled(logger, exception, "cancelled");
        }
    }

    /// <summary>The reminder moves with the booking: the old day's job goes, and a new one is made for the new time.</summary>
    public async Task AfterRescheduledAsync(Appointment before, Appointment after, CancellationToken cancellationToken)
    {
        if (!settings.Value.IsEnabled)
        {
            return;
        }

        try
        {
            string? phone = await reminders.FindPhoneAsync(before, cancellationToken);
            await reminders.CancelAsync(before, cancellationToken);
            if (phone is not null)
            {
                await reminders.ScheduleAsync(after, phone, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotHandled(logger, exception, "rescheduled");
        }
    }

    [LoggerMessage(EventName = "SquareBookingHasNoPhone", Level = LogLevel.Information, Message = "Booking {BookingId} was made on Square and its customer has no usable phone, so it gets no texts.")]
    private static partial void LogNoPhone(ILogger logger, string bookingId);

    [LoggerMessage(EventName = "BookingTextNotHandled", Level = LogLevel.Error, Message = "The texts for a booking that was {Change} couldn't be handled.")]
    private static partial void LogNotHandled(ILogger logger, Exception exception, string change);
}

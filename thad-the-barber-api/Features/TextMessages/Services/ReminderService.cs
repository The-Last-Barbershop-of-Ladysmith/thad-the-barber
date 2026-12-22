using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.Booking.Services;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Features.TextMessages.Models;
using ThadTheBarber.Api.Infrastructure.Storage.Configuration;
using ThadTheBarber.Api.Infrastructure.Storage.Models;
using ThadTheBarber.Api.Infrastructure.Storage.Services;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>
/// Keeps one reminder job per booking and sends the ones that are due. A job is made when the booking is, unless the
/// booking starts sooner than <see cref="TextMessagesSettings.ReminderLead"/> away (its confirmation is the reminder).
/// A run reads only the days a reminder can fall in. It takes a job with an ETag write (Pending to Claimed) before it
/// texts, so two runs, or two instances, never send the same one; if Twilio refused the text the job goes back to
/// Pending for the next run, and if Twilio didn't answer it stays Claimed, since the text may have gone.
/// </summary>
public sealed partial class ReminderService(
    ISquareService square,
    IMediaStorage storage,
    IOptions<MediaStorageSettings> storageSettings,
    IOptions<TextMessagesSettings> settings,
    ManageTokenSigner manageTokens,
    TextMessageSender sender,
    TimeProvider time,
    ILogger<ReminderService> logger)
{
    /// <summary>A reminder falls within its lead of the start, so the start is at most this many local days ahead.</summary>
    private const int DaysAhead = 2;

    /// <summary>
    /// Creates the booking's job, and leaves an existing one alone, so a retried booking can't make a sent reminder pending
    /// again. A job for another time on the same day (a booking moved in Square, which this isn't told about) that hasn't gone
    /// out is replaced, since it would be skipped as no longer held. A booking made too close to its start gets a skipped job,
    /// which keeps its phone for a reschedule to a later time.
    /// </summary>
    public async Task ScheduleAsync(Appointment appointment, string phone, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        bool isTooSoon = appointment.StartAt - now < settings.Value.ReminderLead;
        TimeZoneInfo zone = await GetShopZoneAsync(cancellationToken);
        ReminderJob job = new(
            appointment.Id,
            phone,
            appointment.StartAt,
            isTooSoon ? ReminderState.Skipped : ReminderState.Pending,
            isTooSoon ? now : null,
            null
        );
        string container = storageSettings.Value.ContentContainerName;
        string blobName = TextBlobNames.Reminder(zone.ToLocalDate(appointment.StartAt), appointment.Id);
        if (await storage.TryWriteNewTextAsync(container, blobName, TextJson.Write(job), cancellationToken))
        {
            return;
        }

        StoredText? stored = await storage.ReadTextWithETagAsync(container, blobName, cancellationToken);
        if (stored is null)
        {
            return;
        }

        ReminderJob existing = TextJson.Read<ReminderJob>(stored.Text);
        bool isForAnotherTime = existing.StartAt != appointment.StartAt;
        bool hasNotGoneOut = existing.State is ReminderState.Pending or ReminderState.Skipped;
        if (isForAnotherTime && hasNotGoneOut)
        {
            await storage.TryReplaceTextAsync(container, blobName, TextJson.Write(job), stored.ETag, cancellationToken);
        }
    }

    /// <summary>The phone the booking's texts are for, or null when the customer didn't ask for them.</summary>
    public async Task<string?> FindPhoneAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        TimeZoneInfo zone = await GetShopZoneAsync(cancellationToken);
        string? text = await storage.ReadTextAsync(
            storageSettings.Value.ContentContainerName,
            TextBlobNames.Reminder(zone.ToLocalDate(appointment.StartAt), appointment.Id),
            cancellationToken
        );

        return text is null ? null : TextJson.Read<ReminderJob>(text).Phone;
    }

    public async Task CancelAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        TimeZoneInfo zone = await GetShopZoneAsync(cancellationToken);
        await storage.DeleteAsync(
            storageSettings.Value.ContentContainerName,
            TextBlobNames.Reminder(zone.ToLocalDate(appointment.StartAt), appointment.Id),
            cancellationToken
        );
    }

    /// <summary>Sends every reminder that is due now; returns how many were sent.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        ShopDetails shop = await square.GetShopDetailsAsync(cancellationToken);
        TimeZoneInfo zone = shop.GetTimeZone();
        string container = storageSettings.Value.ContentContainerName;
        DateTimeOffset now = time.GetUtcNow();
        DateOnly today = zone.ToLocalDate(now);
        int sentCount = 0;
        for (int dayOffset = 0; dayOffset <= DaysAhead; dayOffset++)
        {
            List<StoredBlob> jobs = await storage.ListAsync(container, TextBlobNames.ReminderDayPrefix(today.AddDays(dayOffset)), cancellationToken);
            foreach (StoredBlob blob in jobs)
            {
                try
                {
                    if (await TrySendReminderAsync(container, blob.Name, shop, zone, now, cancellationToken))
                    {
                        sentCount++;
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    LogJobFailed(logger, exception);
                }
            }
        }

        return sentCount;
    }

    private async Task<bool> TrySendReminderAsync(
        string container,
        string blobName,
        ShopDetails shop,
        TimeZoneInfo zone,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        StoredText? stored = await storage.ReadTextWithETagAsync(container, blobName, cancellationToken);
        if (stored is null)
        {
            return false;
        }

        ReminderJob job = TextJson.Read<ReminderJob>(stored.Text);
        TimeSpan untilStart = job.StartAt - now;
        if (job.State != ReminderState.Pending || untilStart > settings.Value.ReminderLead)
        {
            return false;
        }

        if (untilStart < settings.Value.ReminderMinimumNotice)
        {
            await SkipAsync(container, blobName, job, stored, now, cancellationToken);
            return false;
        }

        Appointment? booking = await square.GetBookingAsync(job.BookingId, cancellationToken);
        bool isStillOn = booking is not null && booking.IsHeldAt(job.StartAt);
        if (!isStillOn)
        {
            await SkipAsync(container, blobName, job, stored, now, cancellationToken);
            return false;
        }

        ReminderJob claimed = job with { State = ReminderState.Claimed };
        if (!await storage.TryReplaceTextAsync(container, blobName, TextJson.Write(claimed), stored.ETag, cancellationToken))
        {
            return false;
        }

        string body = BookingTextMessages.Reminder(shop.Name, zone, job.StartAt, ManageLink(job.BookingId));
        SendAttempt attempt = await sender.TrySendAsync(TextKind.Reminder, job.BookingId, job.Phone, body, cancellationToken);
        ReminderJob? finished = attempt.Outcome switch
        {
            SendOutcome.Sent => claimed with { State = ReminderState.Sent, FinishedAt = time.GetUtcNow(), MessageSid = attempt.MessageSid },
            SendOutcome.OptedOut => claimed with { State = ReminderState.Skipped, FinishedAt = time.GetUtcNow() },
            SendOutcome.Failed or SendOutcome.Disabled => job,
            _ => null,
        };
        if (finished is not null)
        {
            await ReplaceAfterClaimAsync(container, blobName, finished, cancellationToken);
        }

        return attempt.Outcome == SendOutcome.Sent;
    }

    private async Task SkipAsync(string container, string blobName, ReminderJob job, StoredText stored, DateTimeOffset now, CancellationToken cancellationToken) =>
        await storage.TryReplaceTextAsync(container, blobName, TextJson.Write(job with { State = ReminderState.Skipped, FinishedAt = now }), stored.ETag, cancellationToken);

    private async Task ReplaceAfterClaimAsync(string container, string blobName, ReminderJob finished, CancellationToken cancellationToken)
    {
        try
        {
            StoredText? stored = await storage.ReadTextWithETagAsync(container, blobName, cancellationToken);
            if (stored is not null)
            {
                await storage.TryReplaceTextAsync(container, blobName, TextJson.Write(finished), stored.ETag, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogJobNotUpdated(logger, exception, finished.State);
        }
    }

    public string ManageLink(string bookingId) =>
        $"{settings.Value.SiteUrl.TrimEnd('/')}/book/manage/{Uri.EscapeDataString(bookingId)}#t={manageTokens.Sign(bookingId)}";

    private async Task<TimeZoneInfo> GetShopZoneAsync(CancellationToken cancellationToken)
    {
        ShopDetails shop = await square.GetShopDetailsAsync(cancellationToken);
        return shop.GetTimeZone();
    }

    [LoggerMessage(EventName = "ReminderNotUpdated", Level = LogLevel.Warning, Message = "A reminder's job couldn't be moved to {State} after its text was handled.")]
    private static partial void LogJobNotUpdated(ILogger logger, Exception exception, ReminderState state);

    [LoggerMessage(EventName = "RemindersFailed", Level = LogLevel.Error, Message = "One reminder couldn't be handled, so the run went on to the others.")]
    private static partial void LogJobFailed(ILogger logger, Exception exception);
}

using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>
/// Wakes every few minutes, and while the shop's clock is inside the reminder window (see
/// <see cref="TextMessagesSettings.ReminderWindowStartHour"/>) asks <see cref="ReminderService"/> to send what is due.
/// Outside the window the wake touches nothing (the check is the clock), so the night costs no storage reads. A failed
/// run is logged as an error and tried again at the next wake; the jobs are claimed one by one, so a second app instance
/// running too sends nothing twice.
/// </summary>
public sealed partial class ReminderWorker(
    ReminderService reminders,
    ISquareService square,
    IOptions<TextMessagesSettings> settings,
    TimeProvider time,
    ILogger<ReminderWorker> logger) : BackgroundService
{
    public static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(CheckEvery, time);
        try
        {
            do
            {
                await RunIfDueAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // The app is stopping.
        }
    }

    /// <summary>Runs the reminders when the shop's clock is inside the reminder window; returns whether it did.</summary>
    public async Task<bool> RunIfDueAsync(CancellationToken cancellationToken)
    {
        if (!settings.Value.IsEnabled)
        {
            return false;
        }

        try
        {
            ShopDetails shop = await square.GetShopDetailsAsync(cancellationToken);
            TimeZoneInfo zone = shop.GetTimeZone();
            DateTimeOffset now = time.GetUtcNow();
            int hour = TimeZoneInfo.ConvertTime(now, zone).Hour;
            bool isInWindow = hour >= settings.Value.ReminderWindowStartHour && hour < settings.Value.ReminderWindowEndHour;
            if (!isInWindow)
            {
                return false;
            }

            int sent = await reminders.RunAsync(cancellationToken);
            LogRan(logger, sent);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(logger, exception);
            return false;
        }
    }

    [LoggerMessage(EventName = "RemindersRan", Level = LogLevel.Information, Message = "The reminder run sent {Sent} reminders.")]
    private static partial void LogRan(ILogger logger, int sent);

    [LoggerMessage(EventName = "RemindersFailed", Level = LogLevel.Error, Message = "The reminder run failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

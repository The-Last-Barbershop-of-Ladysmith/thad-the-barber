using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>
/// Wakes every few minutes, and while the shop's clock is inside the reminder window (the shop's opening hours, see
/// <see cref="IsInWindow"/>) asks <see cref="ReminderService"/> to send what is due.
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
            DateTimeOffset shopNow = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone);
            bool isInWindow = IsInWindow(shop, shopNow);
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

    /// <summary>
    /// From the lead before the shop's first opening today until the minimum notice before its last close, so the first
    /// booking of the day gets its reminder and nothing is texted after the last one could be. A day with no hours
    /// uses the configured window, which also keeps a run going every day.
    /// </summary>
    private bool IsInWindow(ShopDetails shop, DateTimeOffset shopNow)
    {
        List<OpeningPeriod> todaysHours = [.. shop.Hours.Where(period => period.Day == shopNow.DayOfWeek)];
        if (todaysHours.Count == 0)
        {
            return shopNow.TimeOfDay >= TimeSpan.FromHours(settings.Value.ReminderWindowStartHour)
                && shopNow.TimeOfDay < TimeSpan.FromHours(settings.Value.ReminderWindowEndHour);
        }

        TimeSpan opens = todaysHours.Min(period => period.Opens).ToTimeSpan();
        // Square writes a close at midnight as 00:00.
        TimeSpan closes = todaysHours.Max(period => period.Closes == TimeOnly.MinValue ? TimeSpan.FromHours(24) : period.Closes.ToTimeSpan());
        return shopNow.TimeOfDay >= opens - settings.Value.ReminderLead && shopNow.TimeOfDay < closes - settings.Value.ReminderMinimumNotice;
    }

    [LoggerMessage(EventName = "RemindersRan", Level = LogLevel.Information, Message = "The reminder run sent {Sent} reminders.")]
    private static partial void LogRan(ILogger logger, int sent);

    [LoggerMessage(EventName = "RemindersFailed", Level = LogLevel.Error, Message = "The reminder run failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

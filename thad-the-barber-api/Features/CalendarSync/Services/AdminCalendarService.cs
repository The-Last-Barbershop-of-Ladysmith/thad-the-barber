using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.CalendarSync.Configuration;
using ThadTheBarber.Api.Features.CalendarSync.Exceptions;
using ThadTheBarber.Api.Features.CalendarSync.Models;

namespace ThadTheBarber.Api.Features.CalendarSync.Services;

/// <summary>What the owner's Link calendar panel needs: the shop's account, and sharing the calendar with his own.</summary>
public sealed class AdminCalendarService(IGoogleCalendarClient google, IOptions<GoogleCalendarSettings> settings)
{
    public AdminCalendar Get()
    {
        GoogleCalendarSettings current = EnsureConfigured();
        return new AdminCalendar(current.ShopAccount!, current.CalendarName);
    }

    public async Task ShareAsync(string email, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        try
        {
            await google.ShareAsync(email, cancellationToken);
        }
        catch (GoogleCalendarRequestFailedException exception)
        {
            throw new CalendarUnavailableException($"Google refused to share the calendar ({exception.StatusCode}).", exception);
        }
    }

    private GoogleCalendarSettings EnsureConfigured()
    {
        if (!settings.Value.IsConfigured)
        {
            throw new CalendarUnavailableException("The Google calendar isn't set up.");
        }

        return settings.Value;
    }
}

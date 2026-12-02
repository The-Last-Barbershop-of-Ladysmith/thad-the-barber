using ThadTheBarber.Api.Features.CalendarSync.Models;

namespace ThadTheBarber.Api.Features.CalendarSync.Services;

/// <summary>Every call to the Google Calendar API goes through this interface, so the sync is tested without Google.</summary>
public interface IGoogleCalendarClient
{
    /// <summary>Creates the event, or replaces it when its id exists, which is how a replayed webhook stays one event.</summary>
    Task UpsertEventAsync(CalendarEvent calendarEvent, CancellationToken cancellationToken);

    /// <summary>Removes the event; nothing happens when there is none.</summary>
    Task DeleteEventAsync(string eventId, CancellationToken cancellationToken);

    /// <summary>Gives the Google account read access to the calendar and has Google invite it.</summary>
    Task ShareAsync(string email, CancellationToken cancellationToken);
}

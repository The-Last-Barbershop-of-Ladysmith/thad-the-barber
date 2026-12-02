using ThadTheBarber.Api.Features.CalendarSync.Exceptions;
using ThadTheBarber.Api.Features.CalendarSync.Models;
using ThadTheBarber.Api.Features.CalendarSync.Services;

namespace ThadTheBarber.Api.Tests.TestSupport.Fakes;

/// <summary>
/// Stands in for Google Calendar: events are kept by id like Google's, so an upsert of one id is one event. Set
/// <see cref="FailureStatus"/> to make every call fail the way Google does.
/// </summary>
public sealed class FakeGoogleCalendarClient : IGoogleCalendarClient
{
    public Dictionary<string, CalendarEvent> Events { get; } = [];

    public List<string> Shared { get; } = [];

    public int Upserts { get; private set; }

    public int Deletes { get; private set; }

    public int? FailureStatus { get; set; }

    public Task UpsertEventAsync(CalendarEvent calendarEvent, CancellationToken cancellationToken)
    {
        FailIfSet();
        Upserts++;
        Events[calendarEvent.Id] = calendarEvent;
        return Task.CompletedTask;
    }

    public Task DeleteEventAsync(string eventId, CancellationToken cancellationToken)
    {
        FailIfSet();
        Deletes++;
        Events.Remove(eventId);
        return Task.CompletedTask;
    }

    public Task ShareAsync(string email, CancellationToken cancellationToken)
    {
        FailIfSet();
        Shared.Add(email);
        return Task.CompletedTask;
    }

    private void FailIfSet()
    {
        if (FailureStatus is { } status)
        {
            throw new GoogleCalendarRequestFailedException(status);
        }
    }
}

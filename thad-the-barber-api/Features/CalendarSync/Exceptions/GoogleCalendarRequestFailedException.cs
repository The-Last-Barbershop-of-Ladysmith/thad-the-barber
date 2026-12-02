namespace ThadTheBarber.Api.Features.CalendarSync.Exceptions;

/// <summary>A Google call failed. Carries the HTTP status only: Google's response can repeat what was sent, a customer's name and phone (BR-23).</summary>
public sealed class GoogleCalendarRequestFailedException(int statusCode)
    : Exception($"Google Calendar answered {statusCode}.")
{
    public int StatusCode { get; } = statusCode;
}

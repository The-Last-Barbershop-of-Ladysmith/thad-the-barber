using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.CalendarSync.Configuration;
using ThadTheBarber.Api.Features.CalendarSync.Exceptions;
using ThadTheBarber.Api.Features.CalendarSync.Models;

namespace ThadTheBarber.Api.Features.CalendarSync.Services;

/// <summary>
/// Google Calendar's REST API with the shop account's refresh token; the one-time consent asks for
/// <c>https://www.googleapis.com/auth/calendar</c>, which covers events and sharing. A Google failure becomes
/// <see cref="GoogleCalendarRequestFailedException"/>, which holds the status and nothing Google sent back.
/// </summary>
public sealed class GoogleCalendarClient(HttpClient http, IOptions<GoogleCalendarSettings> settings, TimeProvider time)
    : IGoogleCalendarClient
{
    public const string HttpClientName = "GoogleCalendar";
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private const string CalendarUrl = "https://www.googleapis.com/calendar/v3/calendars/";
    private static readonly TimeSpan tokenMargin = TimeSpan.FromMinutes(1);

    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt;

    public async Task UpsertEventAsync(CalendarEvent calendarEvent, CancellationToken cancellationToken)
    {
        object body = new
        {
            id = calendarEvent.Id,
            status = "confirmed",
            summary = calendarEvent.Summary,
            description = calendarEvent.Description,
            start = new { dateTime = calendarEvent.StartAt.ToUniversalTime().ToString("O") },
            end = new { dateTime = calendarEvent.EndAt.ToUniversalTime().ToString("O") },
            extendedProperties = new { @private = new { squareBookingId = calendarEvent.SquareBookingId } },
        };
        using HttpResponseMessage updated = await SendAsync(HttpMethod.Put, EventUrl(calendarEvent.Id), body, cancellationToken);
        if (updated.StatusCode == HttpStatusCode.NotFound)
        {
            using HttpResponseMessage created = await SendAsync(HttpMethod.Post, EventsUrl(), body, cancellationToken);
            EnsureSuccess(created);
            return;
        }

        EnsureSuccess(updated);
    }

    public async Task DeleteEventAsync(string eventId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await SendAsync(HttpMethod.Delete, EventUrl(eventId), null, cancellationToken);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return;
        }

        EnsureSuccess(response);
    }

    public async Task ShareAsync(string email, CancellationToken cancellationToken)
    {
        object body = new
        {
            role = "reader",
            scope = new { type = "user", value = email },
        };
        using HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            $"{CalendarUrl}{Uri.EscapeDataString(settings.Value.CalendarId!)}/acl?sendNotifications=true",
            body,
            cancellationToken);
        EnsureSuccess(response);
    }

    private string EventsUrl() => $"{CalendarUrl}{Uri.EscapeDataString(settings.Value.CalendarId!)}/events";

    private string EventUrl(string eventId) => $"{EventsUrl()}/{Uri.EscapeDataString(eventId)}";

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync(cancellationToken));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await http.SendAsync(request, cancellationToken);
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (_accessToken is not null && time.GetUtcNow() < _accessTokenExpiresAt - tokenMargin)
        {
            return _accessToken;
        }

        GoogleCalendarSettings current = settings.Value;
        using HttpResponseMessage response = await http.PostAsync(
            TokenUrl,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = current.ClientId!,
                ["client_secret"] = current.ClientSecret!,
                ["refresh_token"] = current.RefreshToken!,
                ["grant_type"] = "refresh_token",
            }),
            cancellationToken);
        EnsureSuccess(response);
        TokenResponse token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
            ?? throw new GoogleCalendarRequestFailedException((int)response.StatusCode);
        _accessToken = token.AccessToken;
        _accessTokenExpiresAt = time.GetUtcNow().AddSeconds(token.ExpiresIn);
        return _accessToken;
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new GoogleCalendarRequestFailedException((int)response.StatusCode);
        }
    }

    private sealed record TokenResponse(
        [property: System.Text.Json.Serialization.JsonPropertyName("access_token")] string AccessToken,
        [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")] int ExpiresIn
    );
}

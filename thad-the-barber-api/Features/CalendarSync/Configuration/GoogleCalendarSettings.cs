namespace ThadTheBarber.Api.Features.CalendarSync.Configuration;

/// <summary>
/// The shop's Google calendar (#362). <see cref="CalendarId"/> and <see cref="ShopAccount"/> are in
/// <c>appsettings.{Environment}.json</c>; the OAuth client and the refresh token from the one-time consent are Key Vault
/// secrets (<c>GoogleCalendar--ClientId</c>, <c>--ClientSecret</c>, <c>--RefreshToken</c>); without its own
/// <c>ClientId</c> it uses the admin sign-in's <c>Admin:GoogleClientId</c>, when both are one OAuth client (the secret and refresh
/// token are still the calendar's own). Until all are set the sync does
/// nothing and booking is unaffected.
/// </summary>
public sealed class GoogleCalendarSettings
{
    public const string SectionName = "GoogleCalendar";

    public string? CalendarId { get; init; }

    public string? ShopAccount { get; init; }

    public string CalendarName { get; init; } = "Thad the Barber";

    public string? ClientId { get; set; }

    public string? ClientSecret { get; init; }

    public string? RefreshToken { get; init; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(CalendarId)
        && !string.IsNullOrWhiteSpace(ShopAccount)
        && !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(ClientSecret)
        && !string.IsNullOrWhiteSpace(RefreshToken);
}

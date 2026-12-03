using ThadTheBarber.Api.Features.CalendarSync.Services;

namespace ThadTheBarber.Api.Features.CalendarSync.Configuration;

public static class CalendarSyncSetup
{
    public static IServiceCollection AddCalendarSync(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<GoogleCalendarSettings>()
            .Bind(configuration.GetSection(GoogleCalendarSettings.SectionName))
            .PostConfigure(settings => settings.ClientId = string.IsNullOrWhiteSpace(settings.ClientId)
                ? configuration["Admin:GoogleClientId"]
                : settings.ClientId);
        services.AddHttpClient<IGoogleCalendarClient, GoogleCalendarClient>(GoogleCalendarClient.HttpClientName, client =>
            client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<CalendarSyncService>();
        services.AddSingleton<AdminCalendarService>();
        return services;
    }
}

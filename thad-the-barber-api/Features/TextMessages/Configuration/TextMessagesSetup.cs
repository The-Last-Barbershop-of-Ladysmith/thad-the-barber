using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.TextMessages.Services;
using ThadTheBarber.Api.Twilio.Configuration;

namespace ThadTheBarber.Api.Features.TextMessages.Configuration;

public static class TextMessagesSetup
{
    public static IServiceCollection AddTextMessages(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TextMessagesSettings>()
            .Bind(configuration.GetSection(TextMessagesSettings.SectionName))
            .Configure<IOptions<TwilioSettings>>((settings, twilio) => settings.IsEnabled = twilio.Value.CanSendTexts)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<TextMessagesSettings>, TextMessagesSettingsValidator>();
        services.AddSingleton<TextLog>();
        services.AddSingleton<TextMessageSender>();
        services.AddSingleton<ReminderService>();
        services.AddSingleton<BookingTextService>();
        services.AddSingleton<NewsSignUpTextService>();
        services.AddSingleton<TwilioWebhookService>();
        services.AddSingleton<AnnouncementTextSignal>();
        services.AddSingleton<AnnouncementTextService>();
        services.AddSingleton<AnnouncementTextWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<AnnouncementTextWorker>());
        services.AddSingleton<ReminderWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<ReminderWorker>());
        return services;
    }
}

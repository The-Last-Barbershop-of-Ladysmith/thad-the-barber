using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.TextMessages.Configuration;

namespace ThadTheBarber.Api.Tests.Features.TextMessages.Configuration;

public sealed class TextMessagesSettingsValidatorTests
{
    [Fact]
    public void TextsOffPassesWhateverElseIsSetSoEveryEnvironmentStartsOff()
    {
        Assert.True(Validate(new TextMessagesSettings()).Succeeded);
    }

    [Fact]
    public void TextsOnWithEverythingSetPasses()
    {
        Assert.True(Validate(EnabledSettings()).Succeeded);
    }

    [Fact]
    public void TextsOnWithoutAnHttpsSiteUrlFails()
    {
        TextMessagesSettings settings = EnabledSettings();
        settings.SiteUrl = "http://www.example.com";

        Assert.Contains(nameof(TextMessagesSettings.SiteUrl), Validate(settings).FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLeadMustBeLongerThanTheMinimumNotice()
    {
        TextMessagesSettings settings = EnabledSettings();
        settings.ReminderMinimumNotice = TimeSpan.FromHours(30);

        Assert.Contains(nameof(TextMessagesSettings.ReminderLead), Validate(settings).FailureMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void ReminderHoursMustBeHoursOfTheDay(int hour)
    {
        TextMessagesSettings settings = EnabledSettings();
        settings.ReminderHours = [9, hour];

        Assert.Contains(nameof(TextMessagesSettings.ReminderHours), Validate(settings).FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void ThereMustBeAtLeastOneReminderHour()
    {
        TextMessagesSettings settings = EnabledSettings();
        settings.ReminderHours = [];

        Assert.False(Validate(settings).Succeeded);
    }

    [Fact]
    public void ALeadLongerThanTheReminderRunLooksAheadFails()
    {
        TextMessagesSettings settings = EnabledSettings();
        settings.ReminderLead = TimeSpan.FromHours(72);

        Assert.Contains(nameof(TextMessagesSettings.ReminderLead), Validate(settings).FailureMessage, StringComparison.Ordinal);
    }

    private static ValidateOptionsResult Validate(TextMessagesSettings settings) =>
        new TextMessagesSettingsValidator().Validate(null, settings);

    private static TextMessagesSettings EnabledSettings() => new()
    {
        IsEnabled = true,
        SiteUrl = "https://www.example.com",
    };
}

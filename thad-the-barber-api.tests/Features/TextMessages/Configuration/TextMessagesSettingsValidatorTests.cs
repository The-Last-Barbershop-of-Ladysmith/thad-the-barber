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
    [InlineData(-1, 19)]
    [InlineData(24, 24)]
    [InlineData(7, 0)]
    [InlineData(7, 25)]
    [InlineData(12, 12)]
    [InlineData(15, 9)]
    public void TheReminderWindowMustBeHoursOfTheDayInOrder(int startHour, int endHour)
    {
        TextMessagesSettings settings = EnabledSettings();
        settings.ReminderWindowStartHour = startHour;
        settings.ReminderWindowEndHour = endHour;

        Assert.Contains(nameof(TextMessagesSettings.ReminderWindowStartHour), Validate(settings).FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void AWindowThatRunsAllDayPasses()
    {
        TextMessagesSettings settings = EnabledSettings();
        settings.ReminderWindowStartHour = 0;
        settings.ReminderWindowEndHour = 24;

        Assert.True(Validate(settings).Succeeded);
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

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.CalendarSync.Configuration;

namespace ThadTheBarber.Api.Tests.Features.CalendarSync.Configuration;

public sealed class CalendarSyncSetupTests
{
    [Fact]
    public void WithoutItsOwnClientIdTheCalendarUsesTheAdminSignInsOne() =>
        Assert.Equal("made-up-admin-client", Settings(new Dictionary<string, string?> { ["Admin:GoogleClientId"] = "made-up-admin-client" }).ClientId);

    [Fact]
    public void ItsOwnClientIdWinsWhenBothAreSet() =>
        Assert.Equal(
            "made-up-calendar-client",
            Settings(new Dictionary<string, string?>
            {
                ["Admin:GoogleClientId"] = "made-up-admin-client",
                ["GoogleCalendar:ClientId"] = "made-up-calendar-client",
            }).ClientId);

    [Fact]
    public void TheClientIdAloneDoesNotSwitchTheSyncOn() =>
        Assert.False(Settings(new Dictionary<string, string?> { ["Admin:GoogleClientId"] = "made-up-admin-client" }).IsConfigured);

    private static GoogleCalendarSettings Settings(Dictionary<string, string?> values)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        using ServiceProvider services = new ServiceCollection().AddCalendarSync(configuration).BuildServiceProvider();
        return services.GetRequiredService<IOptions<GoogleCalendarSettings>>().Value;
    }
}

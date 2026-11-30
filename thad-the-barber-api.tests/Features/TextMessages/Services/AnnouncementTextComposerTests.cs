using ThadTheBarber.Api.Features.TextMessages.Services;

namespace ThadTheBarber.Api.Tests.Features.TextMessages.Services;

public sealed class AnnouncementTextComposerTests
{
    [Theory]
    [InlineData("Stop by this Saturday, walk-ins welcome")]
    [InlineData("Non-stop fades all week")]
    [InlineData("Closed Monday")]
    public void AWordingWithoutTheOptOutLinesGetsBoth(string message)
    {
        Assert.Equal($"{message} Reply NEWSOFF to stop shop news only. Reply STOP to opt out.", AnnouncementTextComposer.EnsureOptOutNotice(message));
    }

    [Theory]
    [InlineData("Closed Monday. Reply NEWSOFF to stop shop news only. Reply STOP to opt out.")]
    [InlineData("Closed Monday. reply newsoff to stop news. reply stop to unsubscribe.")]
    public void AWordingThatAlreadyHasBothLinesIsLeftAlone(string message)
    {
        Assert.Equal(message, AnnouncementTextComposer.EnsureOptOutNotice(message));
    }

    [Fact]
    public void AWordingWithOnlyTheStopLineGetsTheNewsOffLine()
    {
        Assert.Equal(
            "Closed Monday. Reply STOP to opt out. Reply NEWSOFF to stop shop news only.",
            AnnouncementTextComposer.EnsureOptOutNotice("Closed Monday. Reply STOP to opt out.")
        );
    }
}

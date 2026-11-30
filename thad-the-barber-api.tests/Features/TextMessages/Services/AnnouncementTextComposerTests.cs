using ThadTheBarber.Api.Features.TextMessages.Services;

namespace ThadTheBarber.Api.Tests.Features.TextMessages.Services;

public sealed class AnnouncementTextComposerTests
{
    [Theory]
    [InlineData("Stop by this Saturday, walk-ins welcome")]
    [InlineData("Non-stop fades all week")]
    [InlineData("Closed Monday")]
    public void AWordingWithoutTheOptOutLineGetsIt(string message)
    {
        Assert.Equal($"{message} {AnnouncementTextComposer.OptOutNotice}", AnnouncementTextComposer.EnsureOptOutNotice(message));
    }

    [Theory]
    [InlineData("Closed Monday. Reply STOP to opt out.")]
    [InlineData("Closed Monday. reply stop to unsubscribe.")]
    public void AWordingThatAlreadyTellsThemToReplyStopIsLeftAlone(string message)
    {
        Assert.Equal(message, AnnouncementTextComposer.EnsureOptOutNotice(message));
    }
}

using ThadTheBarber.Api.Features.TextMessages.Models;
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
    public void AComposedTextWithALongTitleAndBodyStillFitsTheLimitAndEndsWithBothLines()
    {
        string title = new('T', 120);
        string body = "<p>" + new string('b', 600) + "</p>";

        string text = AnnouncementTextComposer.Compose("Made-Up Fades", title, body, "https://www.example.com");

        Assert.True(text.Length <= AnnouncementTextRequest.MaxMessageLength, $"The text is {text.Length} characters.");
        Assert.EndsWith("Reply NEWSOFF to stop shop news only. Reply STOP to opt out.", text, StringComparison.Ordinal);
        Assert.Contains("...", text, StringComparison.Ordinal);
        Assert.All(text, character => Assert.True(character < 128, "Only plain characters keep the text in one-byte segments."));
    }

    [Fact]
    public void TheTextIsTheShopTheUpdateTagTheTitleAndOnlyTheFirstSentenceThenALinkAndBothLines()
    {
        string text = AnnouncementTextComposer.Compose(
            "Made-Up Fades",
            "Closed for the holiday!",
            "<p>We close at 3 P.M. on Friday. Back Saturday.</p><p>Second paragraph.</p>",
            "https://www.example.com/"
        );

        Assert.Equal(
            "Made-Up Fades: New Shop Update! Closed for the holiday - We close at 3 P.M. on Friday. View more: https://www.example.com Reply NEWSOFF to stop shop news only. Reply STOP to opt out.",
            text);
    }

    [Fact]
    public void AnAnnouncementWithNoBodyIsTheTitleAloneThenTheLink()
    {
        string text = AnnouncementTextComposer.Compose("Made-Up Fades", "Closed Monday", null, "https://www.example.com");

        Assert.Equal(
            "Made-Up Fades: New Shop Update! Closed Monday. View more: https://www.example.com Reply NEWSOFF to stop shop news only. Reply STOP to opt out.",
            text);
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

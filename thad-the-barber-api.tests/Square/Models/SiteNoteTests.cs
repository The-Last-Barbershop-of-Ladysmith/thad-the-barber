using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Tests.Square.Models;

public sealed class SiteNoteTests
{
    [Theory]
    [InlineData("Booked online", true)]
    [InlineData("Booked online\nLeft side shorter.", true)]
    [InlineData("Booked online and more", false)]
    [InlineData("booked online", false)]
    [InlineData("Time off", false)]
    [InlineData("Left side shorter.\nBooked online", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void OnlyTheMarkerAsTheFirstLineMakesASiteNote(string? squareNote, bool isSiteNote)
    {
        Assert.Equal(isSiteNote, SiteNote.IsSiteNote(squareNote));
    }

    [Theory]
    [InlineData(null, "Booked online")]
    [InlineData("", "Booked online")]
    [InlineData("  \r\n ", "Booked online")]
    [InlineData("Æsa wants it short", "Booked online\nÆsa wants it short")]
    [InlineData("one\r\ntwo\rthree", "Booked online\none\ntwo\nthree")]
    [InlineData("a\u0007b\tc", "Booked online\nabc")]
    [InlineData("Booked online", "Booked online\nBooked online")]
    public void TheSiteWritesTheMarkerFirstThenTheCleanedText(string? customerText, string expected)
    {
        Assert.Equal(expected, SiteNote.ToSquareNote(customerText));
    }

    [Theory]
    [InlineData("Booked online", null)]
    [InlineData("Booked online\nLeft side shorter.", "Left side shorter.")]
    [InlineData("Booked online\n\n  spaced  \n", "spaced")]
    [InlineData("A note typed on Square", "A note typed on Square")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void TheCustomerSeesOnlyTheirOwnWords(string? squareNote, string? expected)
    {
        Assert.Equal(expected, SiteNote.ToCustomerText(squareNote));
    }

    [Fact]
    public void AWrittenNoteReadsBackAsTheSameText()
    {
        Assert.Equal("Left side shorter.", SiteNote.ToCustomerText(SiteNote.ToSquareNote("Left side shorter.")));
    }
}

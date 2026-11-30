using ThadTheBarber.Api.Features.TextMessages.Services;

namespace ThadTheBarber.Api.Tests.Features.TextMessages.Services;

public sealed class BookingTextMessagesTests
{
    private const string ManageLink = "https://www.example.com/book/manage/BOOKING1#t=made-up";
    private const string ContactLink = "https://api.example.com/api/shop/contact.vcf";

    private static readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly DateTimeOffset start = new(2026, 12, 1, 20, 30, 0, TimeSpan.Zero);

    [Fact]
    public void TheConfirmationSaysWhenOffersTheCalendarAndTheManageLinkAndTheOptOut()
    {
        string text = BookingTextMessages.Confirmation("Made-Up Fades", zone, start, ManageLink, ContactLink);

        Assert.Equal(
            $"Made-Up Fades: you're booked for Tue, Dec 1 at 3:30 PM. Add to calendar, change, or cancel here: {ManageLink} Save our contact: {ContactLink} Reply STOP to opt out, HELP for help.",
            text
        );
    }

    [Fact]
    public void WithoutAContactLinkTheConfirmationHasNoSaveOurContactLine()
    {
        string text = BookingTextMessages.Confirmation("Made-Up Fades", zone, start, ManageLink, null);

        Assert.DoesNotContain("Save our contact", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReminderCarriesTheManageLinkAndTheOptOut()
    {
        string text = BookingTextMessages.Reminder("Made-Up Fades", zone, start, ManageLink);

        Assert.Contains(ManageLink, text, StringComparison.Ordinal);
        Assert.EndsWith("Reply STOP to opt out, HELP for help.", text, StringComparison.Ordinal);
    }
}

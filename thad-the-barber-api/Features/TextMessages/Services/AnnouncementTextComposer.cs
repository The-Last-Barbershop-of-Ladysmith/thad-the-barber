using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ThadTheBarber.Api.Features.TextMessages.Models;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>Turns an announcement into text-message wording, and names its send record.</summary>
public static partial class AnnouncementTextComposer
{
    private const string NewsOffNotice = "Reply NEWSOFF to stop shop news only.";

    private const string StopNotice = "Reply STOP to opt out.";

    /// <summary>What ends every news text: NEWSOFF leaves the news and keeps the booking texts, STOP ends them all.</summary>
    public const string OptOutNotice = NewsOffNotice + " " + StopNotice;

    private const int MaxBodyLength = 240;

    private const string BodySeparator = " - ";

    /// <summary>Three dots, not the one-character ellipsis: that character would make the whole text Unicode, which fits far fewer characters in a segment.</summary>
    private const string Ellipsis = "...";

    /// <summary>
    /// "Shop: New Shop Update! Title - First sentence of the body. View more: https://site Reply NEWSOFF to stop shop news only.
    /// Reply STOP to opt out." A text has no link labels, so the address follows "View more:".
    /// </summary>
    public static string Compose(string shopName, string title, string? bodyHtml, string siteUrl)
    {
        string headline = title.Trim().TrimEnd('.', '!', '?');
        string head = $"{shopName}: New Shop Update! {headline}";
        string tail = $" View more: {siteUrl.TrimEnd('/')} {OptOutNotice}";
        int room = Math.Min(MaxBodyLength, AnnouncementTextRequest.MaxMessageLength - head.Length - BodySeparator.Length - tail.Length - 1);
        string sentence = FirstSentence(ToPlainText(bodyHtml ?? string.Empty));
        if (sentence.Length > room)
        {
            sentence = room > Ellipsis.Length ? sentence[..(room - Ellipsis.Length)].TrimEnd() + Ellipsis : string.Empty;
        }

        return (sentence.Length > 0 ? $"{head}{BodySeparator}{sentence}" : $"{head}.") + tail;
    }

    /// <summary>Up to the first full stop, "!" or "?" that ends a sentence (the next word starts with a capital or digit), else all of it.</summary>
    public static string FirstSentence(string plainText)
    {
        Match end = SentenceEnd().Match(plainText);
        return end.Success ? plainText[..(end.Index + 1)] : plainText;
    }

    /// <summary>
    /// The admin's wording with the missing opt-out lines added, since every news text must carry both: "Reply STOP"
    /// (a bare "stop" in the wording doesn't count) and NEWSOFF.
    /// </summary>
    public static string EnsureOptOutNotice(string message)
    {
        string trimmed = message.Trim();
        string withNewsOff = trimmed.Contains("NEWSOFF", StringComparison.OrdinalIgnoreCase) ? trimmed : $"{trimmed} {NewsOffNotice}";
        return withNewsOff.Contains("Reply STOP", StringComparison.OrdinalIgnoreCase) ? withNewsOff : $"{withNewsOff} {StopNotice}";
    }

    /// <summary>The send record's id: the first day and the title, so the same announcement is the same id however it was edited otherwise.</summary>
    public static string SendId(DateOnly startDate, string title)
    {
        string normalized = $"{startDate:yyyy-MM-dd}|{WhitespaceRun().Replace(title.Trim(), " ").ToLowerInvariant()}";
        return $"{startDate:yyyyMMdd}-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))[..12]}";
    }

    public static string ToPlainText(string html)
    {
        string withBreaks = BlockEnd().Replace(html, " ");
        string withoutTags = Tag().Replace(withBreaks, string.Empty);
        return WhitespaceRun().Replace(WebUtility.HtmlDecode(withoutTags), " ").Trim();
    }

    [GeneratedRegex(@"</(p|li|h[1-6]|div)>|<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRun();

    [GeneratedRegex(@"[.!?](?=\s+[A-Z0-9])")]
    private static partial Regex SentenceEnd();
}

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>Turns an announcement into text-message wording, and names its send record.</summary>
public static partial class AnnouncementTextComposer
{
    public const string NewsOffNotice = "Reply NEWSOFF to stop shop news only.";

    public const string StopNotice = "Reply STOP to opt out.";

    /// <summary>What ends every news text: NEWSOFF leaves the news and keeps the booking texts, STOP ends them all.</summary>
    public const string OptOutNotice = NewsOffNotice + " " + StopNotice;

    private const int MaxBodyLength = 240;

    /// <summary>"Shop: Title. First part of the body… https://site Reply NEWSOFF to stop shop news only. Reply STOP to opt out."</summary>
    public static string Compose(string shopName, string title, string? bodyHtml, string siteUrl)
    {
        string body = ToPlainText(bodyHtml ?? string.Empty);
        if (body.Length > MaxBodyLength)
        {
            body = body[..MaxBodyLength].TrimEnd() + "…";
        }

        string headline = title.Trim().TrimEnd('.', '!', '?');
        string lead = body.Length > 0 ? $"{shopName}: {headline}. {body}" : $"{shopName}: {headline}.";
        return $"{lead} {siteUrl.TrimEnd('/')} {OptOutNotice}";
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
}

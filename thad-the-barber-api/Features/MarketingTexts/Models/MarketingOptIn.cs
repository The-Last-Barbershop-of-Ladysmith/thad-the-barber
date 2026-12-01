namespace ThadTheBarber.Api.Features.MarketingTexts.Models;

/// <summary>
/// A phone (E.164) that asked for the shop's news texts, when, where, and under which wording of the consent text. A
/// new sign-up is pending (<see cref="PendingSince"/>) until the phone replies YES to the confirmation text, so a number
/// typed in by someone else is never texted news. Once <see cref="OptedOutAt"/> is set (they replied STOP) the phone
/// gets no more news texts until it signs up again.
/// </summary>
public sealed record MarketingOptIn(
    string Phone,
    DateTimeOffset ConsentedAt,
    MarketingOptInSource Source,
    string ConsentTextVersion,
    DateTimeOffset? OptedOutAt,
    DateTimeOffset? PendingSince = null
)
{
    /// <summary>The wording of the sign-up consent as of this version; change it with the text on the form and the Terms page.</summary>
    public const string CurrentConsentTextVersion = "2026-11-30";

    public bool IsActive => OptedOutAt is null && PendingSince is null;

    public bool IsPending => OptedOutAt is null && PendingSince is not null;
}

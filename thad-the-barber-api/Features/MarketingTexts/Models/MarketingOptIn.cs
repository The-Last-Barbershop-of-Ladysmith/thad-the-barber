namespace ThadTheBarber.Api.Features.MarketingTexts.Models;

/// <summary>
/// A phone (E.164) that asked for the shop's news texts, when, where, and under which wording of the consent text. The
/// ticked box or the sign-up form is the consent, so a phone is listed at once. Once <see cref="OptedOutAt"/> is set
/// (they replied STOP) the phone gets no more news texts until it signs up again. An older blob's <c>pendingSince</c>
/// field, from when a YES reply was asked for, is ignored.
/// </summary>
public sealed record MarketingOptIn(
    string Phone,
    DateTimeOffset ConsentedAt,
    MarketingOptInSource Source,
    string ConsentTextVersion,
    DateTimeOffset? OptedOutAt
)
{
    /// <summary>The wording of the sign-up consent as of this version; change it with the text on the form and the Terms page.</summary>
    public const string CurrentConsentTextVersion = "2026-12-05";

    public bool IsActive => OptedOutAt is null;
}

namespace ThadTheBarber.Api.Features.TextMessages.Models;

/// <summary>Why a text was sent, as written in the message log.</summary>
public enum TextKind
{
    Confirmation,
    Reminder,
    Announcement,

    /// <summary>The welcome text sent to a new news sign-up.</summary>
    NewsConfirmation,

    /// <summary>The reply to a news sign-up for a phone that is already listed.</summary>
    NewsAlreadyListed,

    /// <summary>Twilio's report of how a text ended up (delivered, undelivered, failed), found by the text's message SID.</summary>
    Delivery,
}

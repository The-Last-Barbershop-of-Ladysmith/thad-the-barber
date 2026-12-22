namespace ThadTheBarber.Api.Features.TextMessages.Configuration;

/// <summary>
/// The shop's own booking texts (confirmation with the manage link, one reminder) and its announcement texts. They are on
/// wherever Twilio can send texts (a Messaging Service or a sender number is set). Dev, test and prod all use the one
/// registered Messaging Service for now, so all three text real phones; Square's own confirmations and reminders must be
/// off in any environment where these are on, or customers get two.
/// </summary>
public sealed class TextMessagesSettings
{
    public const string SectionName = "TextMessages";

    /// <summary>Set at startup from the Twilio settings, not from configuration.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>The site customers open, <c>https://…</c> with no trailing slash needed; the manage link is built from it.</summary>
    public string SiteUrl { get; set; } = string.Empty;

    /// <summary>
    /// When set, a booking made on Square's own booking site or in Square (it lacks the note this site gives its own) after
    /// this time gets the same confirmation and reminder texts, sent to the phone on its Square customer. Unset, those
    /// bookings get none, which is how it starts: set it to the moment Square's own confirmations and reminders are turned
    /// off, and only once every instance of this API has the change that stamps its own bookings (an older one would leave
    /// them unstamped and they would be texted without the customer's say). Write it with an offset, such as <c>2026-12-23T14:00:00Z</c>,
    /// since one without is read as the server's own time. A booking made earlier isn't texted by us as well as by Square.
    /// </summary>
    public DateTimeOffset? SquareSiteTextsFrom { get; set; }

    /// <summary>How long before a booking its reminder goes out. A booking made closer to its start than this gets no reminder.</summary>
    public TimeSpan ReminderLead { get; set; } = TimeSpan.FromHours(2);

    /// <summary>A reminder not sent by this long before the start is dropped, since it would arrive too late to help.</summary>
    public TimeSpan ReminderMinimumNotice { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// The shop-time hour (0 to 23) the reminder runs start at on a day the shop lists no opening hours; on other days the
    /// window follows the hours. Outside the window nothing is read or sent, which keeps texts out of the night and the
    /// storage reads few.
    /// </summary>
    public int ReminderWindowStartHour { get; set; } = 7;

    /// <summary>The shop-time hour (1 to 24) the reminder runs stop at on a day the shop lists no opening hours.</summary>
    public int ReminderWindowEndHour { get; set; } = 19;
}

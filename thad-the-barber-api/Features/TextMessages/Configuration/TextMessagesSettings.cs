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

    /// <summary>How long before a booking its reminder goes out. A booking made closer to its start than this gets no reminder.</summary>
    public TimeSpan ReminderLead { get; set; } = TimeSpan.FromHours(24);

    /// <summary>A reminder not sent by this long before the start is dropped, since it would arrive too late to help.</summary>
    public TimeSpan ReminderMinimumNotice { get; set; } = TimeSpan.FromHours(2);

    /// <summary>
    /// The hours of the shop's day (0 to 23) when the reminder run looks for reminders due. A few daytime hours keep
    /// texts out of the night and keep the storage reads few.
    /// </summary>
    public List<int> ReminderHours { get; set; } = [9, 12, 15, 18];
}

using System.Globalization;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>The wording of the booking texts. Each carries the unique manage link and "Reply STOP to opt out, HELP for help", as in the campaign's approved sample messages.</summary>
public static class BookingTextMessages
{
    /// <summary>The first text a customer gets, so it also offers the shop's contact card (<paramref name="contactLink"/>, left out when there is none).</summary>
    public static string Confirmation(string shopName, TimeZoneInfo zone, DateTimeOffset startAt, string manageLink, string? contactLink)
    {
        string saveContact = contactLink is null ? string.Empty : $" Save our contact: {contactLink}";
        return $"{shopName}: you're booked for {Format(zone, startAt)}. Add to calendar, change, or cancel here: {manageLink}{saveContact} Reply STOP to opt out, HELP for help.";
    }

    public static string Reminder(string shopName, TimeZoneInfo zone, DateTimeOffset startAt, string manageLink) =>
        $"{shopName}: a reminder that you're booked for {Format(zone, startAt)}. Need to change or cancel? {manageLink} Reply STOP to opt out, HELP for help.";

    /// <summary>The time on the shop's clock, like "Fri, Nov 20 at 3:30 PM" (every booking time shows there).</summary>
    public static string Format(TimeZoneInfo zone, DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant, zone).ToString("ddd, MMM d 'at' h:mm tt", CultureInfo.InvariantCulture);
}

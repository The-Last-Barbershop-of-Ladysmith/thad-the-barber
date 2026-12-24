namespace ThadTheBarber.Api.Features.Booking.Models;

/// <summary>
/// A booking seen through its manage link, which only the booker holds (their confirmation text and calendar event, or a
/// phone that passed the text-code check): its time and the booker's own name, phone and note. <see cref="CanChange"/>
/// is false once it's cancelled or its start time has passed, by the server's clock (BR-07). <see cref="CanEditNote"/>
/// is true while it can change and was made on this site; the note is only the customer's words, never the site's marker.
/// </summary>
public sealed record ManagedBooking(
    string Id,
    DateTimeOffset StartAt,
    bool IsCancelled,
    bool CanChange,
    string? Name,
    string? Phone,
    string? Note,
    bool CanEditNote
);

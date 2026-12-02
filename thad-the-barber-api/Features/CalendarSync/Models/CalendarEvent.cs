namespace ThadTheBarber.Api.Features.CalendarSync.Models;

/// <summary>One booking on the shop's calendar. <see cref="Id"/> is derived from <see cref="SquareBookingId"/>, so a booking is one event.</summary>
public sealed record CalendarEvent(
    string Id,
    string SquareBookingId,
    string Summary,
    string Description,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt
);

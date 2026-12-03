namespace ThadTheBarber.Api.Features.AdminBookings.Models;

/// <summary>
/// A booking on the owner's calendar. <see cref="Customer"/> is null when Square has no customer for it (a booking made
/// in the Square app without one). <see cref="CanChange"/> is false once it has started, by the server's clock.
/// </summary>
public sealed record AdminBooking(
    string Id,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    bool CanChange,
    AdminCustomer? Customer
);

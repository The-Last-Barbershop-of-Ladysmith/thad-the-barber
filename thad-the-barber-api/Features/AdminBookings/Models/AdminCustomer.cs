namespace ThadTheBarber.Api.Features.AdminBookings.Models;

/// <summary>
/// A customer as the signed-in owner sees them (the BR-20 exception, BR-47): name and phone only, never booking
/// history. <see cref="Phone"/> is E.164, or null for a customer Square holds no usable US number for.
/// </summary>
public sealed record AdminCustomer(
    string Id,
    string Name,
    string? Phone
);

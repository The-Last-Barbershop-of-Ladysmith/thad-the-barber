namespace ThadTheBarber.Api.Square.Models;

/// <summary>A Square customer: <see cref="Name"/> joins the given and family names, <see cref="Phone"/> is as Square holds it.</summary>
public sealed record SquareCustomer(
    string Id,
    string Name,
    string? Phone
);

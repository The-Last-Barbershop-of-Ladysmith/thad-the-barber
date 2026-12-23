namespace ThadTheBarber.Api.Square.Models;

/// <summary><see cref="IsTimeOff"/> marks the one placeholder customer whose bookings block the owner's time off.</summary>
public sealed record SquareCustomer(
    string Id,
    string Name,
    string? Phone,
    bool IsTimeOff = false
)
{
    public const string TimeOffReferenceId = "ttb-time-off";
}

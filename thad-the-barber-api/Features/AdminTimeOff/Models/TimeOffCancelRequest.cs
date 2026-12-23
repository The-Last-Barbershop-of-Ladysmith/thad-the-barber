using System.ComponentModel.DataAnnotations;

namespace ThadTheBarber.Api.Features.AdminTimeOff.Models;

/// <summary>The ids of the time-off bookings to open up again, as <c>GET /api/admin/bookings</c> returned them.</summary>
public sealed record TimeOffCancelRequest(
    [property: Required] List<string> BookingIds
) : IValidatableObject
{
    public const int MaxBookingIds = 1000;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BookingIds is null || BookingIds.Count is 0 or > MaxBookingIds || BookingIds.Any(string.IsNullOrWhiteSpace))
        {
            yield return new ValidationResult($"Send 1 to {MaxBookingIds} booking ids.", [nameof(BookingIds)]);
        }
    }
}

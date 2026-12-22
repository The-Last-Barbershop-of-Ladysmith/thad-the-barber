using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ThadTheBarber.Api.Features.Booking.Services;

namespace ThadTheBarber.Api.Features.AdminTimeOff.Models;

/// <summary>
/// The owner takes the days from <see cref="From"/> through <see cref="To"/> (shop timezone) off. Without times the
/// shop's whole open day is taken; with both <see cref="StartTime"/> and <see cref="EndTime"/> (shop time) only that
/// part of each day is, rounded out to the whole open times it touches.
/// </summary>
public sealed record TimeOffRequest(
    [property: JsonRequired] DateOnly From,
    [property: JsonRequired] DateOnly To,
    TimeOnly? StartTime = null,
    TimeOnly? EndTime = null
) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (To < From || To.DayNumber - From.DayNumber >= AvailabilityService.MaxDayCount)
        {
            yield return new ValidationResult($"Use a day from {nameof(From)} to {AvailabilityService.MaxDayCount} days later.", [nameof(To)]);
        }

        if ((StartTime is null) != (EndTime is null))
        {
            yield return new ValidationResult("Send both times or neither.", [nameof(StartTime), nameof(EndTime)]);
        }
        else if (EndTime <= StartTime)
        {
            yield return new ValidationResult($"Use a time after {nameof(StartTime)}.", [nameof(EndTime)]);
        }
    }
}

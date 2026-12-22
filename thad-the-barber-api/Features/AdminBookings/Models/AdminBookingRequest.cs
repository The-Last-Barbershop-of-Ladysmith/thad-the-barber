using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ThadTheBarber.Api.Common.Extensions;

namespace ThadTheBarber.Api.Features.AdminBookings.Models;

/// <summary>
/// The owner books an open time (one of the UTC starts availability returned, sent back unchanged) for exactly one of an
/// existing <see cref="CustomerId"/> or a <see cref="NewCustomer"/> to create. <see cref="IdempotencyKey"/> is a UUID the
/// client makes once per attempt. <see cref="HasTextConsent"/> is the owner's word that the customer asked for the
/// confirmation text and one reminder, as the box on the public form is (BR-25); without it the customer isn't texted.
/// </summary>
public sealed record AdminBookingRequest(
    [property: JsonRequired] DateTimeOffset StartAt,
    [property: JsonRequired] Guid IdempotencyKey,
    string? CustomerId = null,
    NewCustomerRequest? NewCustomer = null,
    bool HasTextConsent = false
) : IValidatableObject
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 250;
    public const string PhonePattern = @"^\+1\d{10}$";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((CustomerId is null) == (NewCustomer is null))
        {
            yield return new ValidationResult("Send either customerId or newCustomer.", [nameof(CustomerId), nameof(NewCustomer)]);
            yield break;
        }

        if (CustomerId is not null && string.IsNullOrWhiteSpace(CustomerId))
        {
            yield return new ValidationResult("Send a customer id.", [nameof(CustomerId)]);
        }

        if (NewCustomer is null)
        {
            yield break;
        }

        int nameLength = CustomerNames.Collapse(NewCustomer.Name).Length;
        if (nameLength is < MinNameLength or > MaxNameLength)
        {
            yield return new ValidationResult($"Use {MinNameLength} to {MaxNameLength} characters.", [$"{nameof(NewCustomer)}.{nameof(NewCustomerRequest.Name)}"]);
        }

        if (!Regex.IsMatch(NewCustomer.Phone ?? string.Empty, PhonePattern))
        {
            yield return new ValidationResult("Use +1 and 10 digits.", [$"{nameof(NewCustomer)}.{nameof(NewCustomerRequest.Phone)}"]);
        }
    }
}

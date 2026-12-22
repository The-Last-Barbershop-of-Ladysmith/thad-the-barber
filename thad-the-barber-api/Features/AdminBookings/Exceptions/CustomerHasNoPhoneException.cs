using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.AdminBookings.Exceptions;

/// <summary>The booking's customer has no phone Square holds in a form we can text, so there is nowhere to send the text.</summary>
public sealed class CustomerHasNoPhoneException(string message)
    : ProblemException(
        StatusCodes.Status409Conflict,
        "customer_has_no_phone",
        "That customer has no phone to text.",
        message,
        null
    );

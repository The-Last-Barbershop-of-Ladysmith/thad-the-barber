using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.AdminBookings.Exceptions;

public sealed class CustomerHasNoPhoneException(string message)
    : ProblemException(
        StatusCodes.Status409Conflict,
        "customer_has_no_phone",
        "That customer has no phone to text.",
        message,
        null
    );

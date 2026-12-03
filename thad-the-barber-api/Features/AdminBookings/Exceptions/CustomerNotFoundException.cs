using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.AdminBookings.Exceptions;

/// <summary>Square has no customer with the id the owner picked, e.g. it was deleted in the Square app meanwhile.</summary>
public sealed class CustomerNotFoundException(string message)
    : ProblemException(
        StatusCodes.Status404NotFound,
        "customer_not_found",
        "That customer wasn't found.",
        message,
        null
    );

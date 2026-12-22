using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.TextMessages.Exceptions;

public sealed class CustomerOptedOutException(string message)
    : ProblemException(
        StatusCodes.Status409Conflict,
        "customer_opted_out",
        "That customer has opted out of texts.",
        message,
        null
    );

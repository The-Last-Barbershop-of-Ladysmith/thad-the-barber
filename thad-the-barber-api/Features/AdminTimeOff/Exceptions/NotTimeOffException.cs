using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.AdminTimeOff.Exceptions;

public sealed class NotTimeOffException(string message)
    : ProblemException(
        StatusCodes.Status409Conflict,
        "not_time_off",
        "That booking is a customer's, not time off.",
        message,
        null
    );

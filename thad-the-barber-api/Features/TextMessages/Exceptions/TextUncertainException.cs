using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.TextMessages.Exceptions;

/// <summary>Twilio didn't answer, so the text may have gone; sending it again could text the customer twice.</summary>
public sealed class TextUncertainException(string message)
    : ProblemException(
        StatusCodes.Status504GatewayTimeout,
        "text_uncertain",
        "The text may or may not have been sent.",
        message,
        null
    );

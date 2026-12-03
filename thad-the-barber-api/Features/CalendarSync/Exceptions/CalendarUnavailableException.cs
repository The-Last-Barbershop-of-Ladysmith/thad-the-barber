using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.CalendarSync.Exceptions;

/// <summary>The shop's calendar isn't set up, or Google refused or didn't answer.</summary>
public sealed class CalendarUnavailableException(string message, Exception? innerException = null)
    : ProblemException(
        StatusCodes.Status503ServiceUnavailable,
        "calendar_unavailable",
        "The calendar isn't available.",
        message,
        innerException
    );

using ThadTheBarber.Api.Common.Exceptions;

namespace ThadTheBarber.Api.Features.Booking.Exceptions;

/// <summary>The booking wasn't made on this site, so its note is Square's and isn't ours to rewrite.</summary>
public sealed class NoteNotEditableException(string message)
    : ProblemException(
        StatusCodes.Status409Conflict,
        "note_not_editable",
        "The note on this appointment can't be changed here.",
        message,
        null
    );

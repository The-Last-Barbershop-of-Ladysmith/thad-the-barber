using System.ComponentModel.DataAnnotations;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.Booking.Models;

/// <summary>The customer's own words for the barber, up to <see cref="SiteNote.MaxLength"/> characters; null or blank clears them.</summary>
public sealed record NoteRequest(
    [MaxLength(SiteNote.MaxLength)] string? Note = null
);

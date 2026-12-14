using System.ComponentModel.DataAnnotations;

namespace ThadTheBarber.Api.Features.Contact.Models;

/// <summary>
/// A message to the shop, sent as form fields so photos can come with it: the <see cref="Phone"/> to answer on (a
/// 10-digit US number in E.164, as in BR-09) and the <see cref="Message"/>. The photos are the form's files.
/// </summary>
public sealed record ContactRequest(
    [Required, RegularExpression(@"^\+1\d{10}$", ErrorMessage = "Use +1 and 10 digits.")] string Phone,
    [Required, MaxLength(2000)] string Message
);

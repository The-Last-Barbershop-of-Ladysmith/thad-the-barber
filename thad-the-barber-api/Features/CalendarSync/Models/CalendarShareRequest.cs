using System.ComponentModel.DataAnnotations;

namespace ThadTheBarber.Api.Features.CalendarSync.Models;

public sealed record CalendarShareRequest(
    [Required, EmailAddress, MaxLength(254)] string Email
);

namespace ThadTheBarber.Api.Features.Contact.Models;

/// <summary>
/// What is saved for one submission, one JSON file each in the private content container. <paramref name="Images"/>
/// are the names of the photos saved beside it, in the order they were sent.
/// </summary>
public sealed record ContactMessage(
    Guid Id,
    DateTimeOffset ReceivedAt,
    string Phone,
    string Message,
    IReadOnlyList<string> Images
);

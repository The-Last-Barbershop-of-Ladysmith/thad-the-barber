using ThadTheBarber.Api.Infrastructure.Storage.Middleware;

namespace ThadTheBarber.Api.Infrastructure.Storage.Models;

/// <summary>
/// Marks an endpoint that takes photos, so the request body limit can be raised for it alone, to
/// <paramref name="MaxRequestBytes"/>: a photo's size for the admin pages, less for a public form.
/// </summary>
public sealed record ImageUploadMetadata(
    int MaxRequestBytes = ImageUploadSizeLimit.MaxRequestBytes
);

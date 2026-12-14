using ThadTheBarber.Api.Common.Exceptions;
using ThadTheBarber.Api.Features.Contact.Models;
using ThadTheBarber.Api.Infrastructure.Storage.Middleware;
using ThadTheBarber.Api.Infrastructure.Storage.Services;

namespace ThadTheBarber.Api.Features.Contact.Services;

/// <summary>
/// The photos of a contact message: at most <see cref="MaxCount"/>, each under <see cref="MaxBytes"/> and really a
/// JPEG, PNG, WebP or AVIF by its first bytes. The page shrinks photos first; these limits are the safety net.
/// </summary>
public static class ContactImages
{
    public const int MaxCount = 3;

    public const int MaxBytes = 5 * 1024 * 1024;

    /// <summary>The most a message can carry: all its photos plus the form around them.</summary>
    public const int MaxRequestBytes = (MaxCount * MaxBytes) + ImageUploadSizeLimit.FormOverheadBytes;

    public static async Task<List<ContactImage>> ReadAsync(IFormFileCollection files, CancellationToken cancellationToken)
    {
        if (files.Count > MaxCount)
        {
            throw new InvalidImageException($"Send up to {MaxCount} photos.");
        }

        List<ContactImage> images = [];
        foreach (IFormFile file in files)
        {
            if (file.Length > MaxBytes)
            {
                throw new InvalidImageException($"A photo is too big. Use ones under {MaxBytes / (1024 * 1024)} MB.");
            }

            byte[] bytes = await ImageUploads.ReadAsync(file, cancellationToken);
            images.Add(new ContactImage(bytes, ImageUploads.InspectOrThrow(bytes)));
        }

        return images;
    }
}

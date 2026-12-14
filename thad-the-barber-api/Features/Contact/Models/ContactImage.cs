using ThadTheBarber.Api.Infrastructure.Storage.Models;

namespace ThadTheBarber.Api.Features.Contact.Models;

/// <summary>A photo sent with a message, once its bytes are known to be an image.</summary>
public sealed record ContactImage(
    byte[] Bytes,
    ImageKind Kind
);

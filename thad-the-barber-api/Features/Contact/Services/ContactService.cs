using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.Contact.Exceptions;
using ThadTheBarber.Api.Features.Contact.Models;
using ThadTheBarber.Api.Infrastructure.Storage.Configuration;
using ThadTheBarber.Api.Infrastructure.Storage.Services;

namespace ThadTheBarber.Api.Features.Contact.Services;

/// <summary>
/// Saves each message as its own file, <c>contact/{time}-{id}.json</c> in the private content container, so
/// simultaneous messages can't overwrite each other, with its photos beside it as <c>contact/{time}-{id}-{n}.{ext}</c>
/// (written first, so a message never names a photo that isn't there). Every message logs <c>ContactNeedsReply</c>,
/// which the Bicep alert watches; it carries the file name only, since the phone number stays in the file and out of
/// telemetry.
/// </summary>
public sealed partial class ContactService(
    IMediaStorage storage,
    IOptions<MediaStorageSettings> settings,
    TimeProvider time,
    ILogger<ContactService> logger)
{
    public const string Folder = "contact/";

    private static readonly JsonSerializerOptions FileOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    public async Task<ContactReceipt> SendAsync(
        ContactRequest request,
        IReadOnlyList<ContactImage> images,
        CancellationToken cancellationToken)
    {
        Guid id = Guid.NewGuid();
        DateTimeOffset receivedAt = time.GetUtcNow();
        string stem = $"{Folder}{receivedAt.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}-{id:N}";
        string fileName = $"{stem}.json";
        List<string> imageNames = [.. images.Select((image, index) => $"{stem}-{index + 1}{image.Kind.Extension}")];
        ContactMessage message = new(
            id,
            receivedAt,
            request.Phone,
            request.Message.Trim(),
            imageNames
        );
        try
        {
            for (int index = 0; index < images.Count; index++)
            {
                await storage.WriteNewBytesAsync(
                    settings.Value.ContentContainerName,
                    imageNames[index],
                    images[index].Bytes,
                    images[index].Kind.ContentType,
                    cancellationToken);
            }

            await storage.WriteNewTextAsync(
                settings.Value.ContentContainerName,
                fileName,
                JsonSerializer.Serialize(message, FileOptions),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new ContactUnavailableException(exception);
        }

        LogNeedsReply(fileName);
        return new ContactReceipt(message.Id);
    }

    [LoggerMessage(EventName = "ContactNeedsReply", Level = LogLevel.Information, Message = "A contact message needs a reply: {FileName}.")]
    private partial void LogNeedsReply(string fileName);
}

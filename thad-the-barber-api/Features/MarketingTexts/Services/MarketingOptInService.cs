using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.MarketingTexts.Exceptions;
using ThadTheBarber.Api.Features.MarketingTexts.Models;
using ThadTheBarber.Api.Infrastructure.Storage.Configuration;
using ThadTheBarber.Api.Infrastructure.Storage.Models;
using ThadTheBarber.Api.Infrastructure.Storage.Services;

namespace ThadTheBarber.Api.Features.MarketingTexts.Services;

/// <summary>
/// Keeps who agreed to the shop's news texts as one small JSON blob per phone, <c>optins/&lt;sha256 of the phone&gt;.json</c> in
/// the private content container. Two people never share a blob, so simultaneous sign-ups can't lose each other, and
/// two changes to the same person are told apart by the blob's ETag: the later write finds the blob changed and reads
/// it again. The hash keeps phones out of blob names, which can reach logs. A phone is listed once with its first
/// consent; it is written again only when it agrees after having opted out. A failure to save a booking's opt-in is
/// logged without the phone and never thrown, because the booking has already been made; a failure to save a sign-up
/// throws, so the visitor is told.
/// </summary>
public sealed partial class MarketingOptInService(
    IMediaStorage storage,
    IOptions<MediaStorageSettings> settings,
    TimeProvider time,
    ILogger<MarketingOptInService> logger,
    LegacyOptInImporter? legacyImporter = null)
{
    public const string Prefix = "optins/";
    private const int MaxAttempts = 5;
    private const int MaxParallelReads = 8;

    private static readonly JsonSerializerOptions FileOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>What names a phone's blob, and stands for the phone wherever it must be remembered without being kept (a send's progress).</summary>
    public static string HashFor(string phone) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(phone)));

    public static string BlobNameFor(string phone) => $"{Prefix}{HashFor(phone)}.json";

    /// <summary>
    /// Lists a booking's sign-up as pending. Null when the phone is already active; otherwise the moment its sign-up became
    /// pending, which names its confirmation text, so asking again while pending retries a text that never went out.
    /// </summary>
    public async Task<DateTimeOffset?> AddAsync(string phone, MarketingOptInSource source, CancellationToken cancellationToken)
    {
        try
        {
            return await SaveAsync(phone, source, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotSaved(logger, exception, source);
            return null;
        }
    }

    /// <summary>Lists the form's sign-up as pending, like <see cref="AddAsync"/>.</summary>
    public async Task<DateTimeOffset?> SignUpAsync(string phone, CancellationToken cancellationToken)
    {
        try
        {
            return await SaveAsync(phone, MarketingOptInSource.SignUp, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new MarketingSignUpUnavailableException(exception);
        }
    }

    /// <summary>Records that the phone replied STOP. A phone that never signed up has nothing to change, and nothing is written for it.</summary>
    public async Task OptOutAsync(string phone, CancellationToken cancellationToken)
    {
        await EnsureImportedAsync(cancellationToken);
        string container = settings.Value.ContentContainerName;
        string blobName = BlobNameFor(phone);
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            StoredText? stored = await storage.ReadTextWithETagAsync(container, blobName, cancellationToken);
            if (stored is null)
            {
                return;
            }

            MarketingOptIn current = Read(stored.Text);
            if (current.OptedOutAt is not null)
            {
                return;
            }

            MarketingOptIn optedOut = current with { OptedOutAt = time.GetUtcNow() };
            if (await storage.TryReplaceTextAsync(container, blobName, Serialize(optedOut), stored.ETag, cancellationToken))
            {
                return;
            }
        }

        throw new InvalidOperationException("The opt-out kept conflicting with other changes.");
    }

    /// <summary>
    /// Makes a phone active when it replies YES or START: a pending sign-up is confirmed, and a phone that had opted out
    /// is listed again. A phone that never signed up stays off the list: a reply to a booking text is not consent to
    /// news texts. True when the phone is active now and wasn't before.
    /// </summary>
    public async Task<bool> OptInAgainAsync(string phone, CancellationToken cancellationToken)
    {
        await EnsureImportedAsync(cancellationToken);
        string container = settings.Value.ContentContainerName;
        string blobName = BlobNameFor(phone);
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            StoredText? stored = await storage.ReadTextWithETagAsync(container, blobName, cancellationToken);
            if (stored is null)
            {
                return false;
            }

            MarketingOptIn existing = Read(stored.Text);
            if (existing.IsActive)
            {
                return false;
            }

            if (existing.IsPending)
            {
                if (await storage.TryReplaceTextAsync(container, blobName, Serialize(existing with { PendingSince = null }), stored.ETag, cancellationToken))
                {
                    return true;
                }

                continue;
            }

            MarketingOptIn again = new(
                phone,
                time.GetUtcNow(),
                MarketingOptInSource.Reply,
                MarketingOptIn.CurrentConsentTextVersion,
                null
            );
            if (await storage.TryReplaceTextAsync(container, blobName, Serialize(again), stored.ETag, cancellationToken))
            {
                return true;
            }
        }

        throw new InvalidOperationException("The opt-in kept conflicting with other changes.");
    }

    /// <summary>The people the shop may text its news to now, oldest consent first.</summary>
    public async Task<List<MarketingOptIn>> ListActiveAsync(CancellationToken cancellationToken)
    {
        await EnsureImportedAsync(cancellationToken);
        string container = settings.Value.ContentContainerName;
        List<StoredBlob> blobs = await storage.ListAsync(container, Prefix, cancellationToken);
        ConcurrentBag<MarketingOptIn> active = [];
        await Parallel.ForEachAsync(
            blobs,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = MaxParallelReads,
                CancellationToken = cancellationToken,
            },
            async (StoredBlob blob, CancellationToken token) =>
            {
                string? text = await storage.ReadTextAsync(container, blob.Name, token);
                if (text is not null && Read(text) is { IsActive: true } optIn)
                {
                    active.Add(optIn);
                }
            }
        );

        return [.. active.OrderBy(optIn => optIn.ConsentedAt).ThenBy(optIn => optIn.Phone, StringComparer.Ordinal)];
    }

    private async Task<DateTimeOffset?> SaveAsync(string phone, MarketingOptInSource source, CancellationToken cancellationToken)
    {
        await EnsureImportedAsync(cancellationToken);
        string container = settings.Value.ContentContainerName;
        string blobName = BlobNameFor(phone);
        DateTimeOffset now = time.GetUtcNow();
        MarketingOptIn fresh = new(
            phone,
            now,
            source,
            MarketingOptIn.CurrentConsentTextVersion,
            null,
            now
        );
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            StoredText? stored = await storage.ReadTextWithETagAsync(container, blobName, cancellationToken);
            if (stored is null)
            {
                if (await storage.TryWriteNewTextAsync(container, blobName, Serialize(fresh), cancellationToken))
                {
                    return now;
                }

                continue;
            }

            MarketingOptIn current = Read(stored.Text);
            if (current.IsActive)
            {
                return null;
            }

            if (current.IsPending)
            {
                return current.PendingSince;
            }

            if (await storage.TryReplaceTextAsync(container, blobName, Serialize(fresh), stored.ETag, cancellationToken))
            {
                return now;
            }
        }

        throw new InvalidOperationException("The opt-in kept conflicting with other changes.");
    }

    private Task EnsureImportedAsync(CancellationToken cancellationToken) =>
        legacyImporter?.EnsureImportedAsync(cancellationToken) ?? Task.CompletedTask;

    private static MarketingOptIn Read(string text) =>
        JsonSerializer.Deserialize<MarketingOptIn>(text, FileOptions)
        ?? throw new JsonException("An opt-in blob was empty.");

    private static string Serialize(MarketingOptIn optIn) => JsonSerializer.Serialize(optIn, FileOptions);

    [LoggerMessage(EventName = "MarketingOptInNotSaved", Level = LogLevel.Warning, Message = "A news-texts opt-in from {Source} couldn't be saved.")]
    private static partial void LogNotSaved(ILogger logger, Exception exception, MarketingOptInSource source);
}

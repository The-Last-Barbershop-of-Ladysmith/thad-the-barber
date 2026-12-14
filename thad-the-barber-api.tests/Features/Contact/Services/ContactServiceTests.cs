using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.Contact.Exceptions;
using ThadTheBarber.Api.Features.Contact.Models;
using ThadTheBarber.Api.Features.Contact.Services;
using ThadTheBarber.Api.Infrastructure.Storage.Services;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.Contact.Services;

public sealed class ContactServiceTests
{
    private const string AnyPhone = "+15550100163";

    private readonly FakeMediaStorage _storage = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 14, 15, 30, 45, TimeSpan.Zero));
    private readonly FakeLogger<ContactService> _logger = new();
    private readonly ContactService _contact;

    public ContactServiceTests()
    {
        _contact = new ContactService(_storage, Options.Create(FakeMediaStorageSettings.Create()), _time, _logger);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachMessageIsItsOwnFileNamedByTimeAndId()
    {
        ContactReceipt receipt = await _contact.SendAsync(Request(), [], Cancellation);

        string fileName = Assert.Single(_storage.ContentFiles.Keys);
        Assert.Equal($"contact/20261114T153045Z-{receipt.Id:N}.json", fileName);
    }

    [Fact]
    public async Task TwoMessagesAtTheSameInstantDoNotShareAFile()
    {
        await _contact.SendAsync(Request(), [], Cancellation);
        await _contact.SendAsync(Request(), [], Cancellation);

        Assert.Equal(2, _storage.ContentFiles.Count);
    }

    [Fact]
    public async Task TheFileHoldsThePhoneAndTheTrimmedMessageWithCamelCaseNames()
    {
        ContactReceipt receipt = await _contact.SendAsync(new ContactRequest(AnyPhone, "  It froze.  "), [], Cancellation);

        using JsonDocument file = JsonDocument.Parse(Assert.Single(_storage.ContentFiles.Values));
        JsonElement root = file.RootElement;
        Assert.Equal(receipt.Id, root.GetProperty("id").GetGuid());
        Assert.Equal(_time.GetUtcNow(), root.GetProperty("receivedAt").GetDateTimeOffset());
        Assert.Equal(AnyPhone, root.GetProperty("phone").GetString());
        Assert.Equal("It froze.", root.GetProperty("message").GetString());
        Assert.Empty(root.GetProperty("images").EnumerateArray());
    }

    [Fact]
    public async Task EachPhotoIsSavedBesideTheMessageWithItsKindsExtensionAndContentType()
    {
        ContactImage jpeg = new(ImageBytes.Jpeg, ImageFileInspector.Inspect(ImageBytes.Jpeg)!);
        ContactImage webp = new(ImageBytes.Webp, ImageFileInspector.Inspect(ImageBytes.Webp)!);

        ContactReceipt receipt = await _contact.SendAsync(Request(), [jpeg, webp], Cancellation);

        string stem = $"contact/20261114T153045Z-{receipt.Id:N}";
        Assert.Equal((ImageBytes.Jpeg, "image/jpeg"), _storage.MediaFiles[$"{stem}-1.jpg"]);
        Assert.Equal((ImageBytes.Webp, "image/webp"), _storage.MediaFiles[$"{stem}-2.webp"]);
    }

    [Fact]
    public async Task EveryMessageLogsItsFileNameOnly()
    {
        await _contact.SendAsync(new ContactRequest(AnyPhone, "Private words."), [], Cancellation);

        FakeLogRecord record = Assert.Single(_logger.Collector.GetSnapshot());
        Dictionary<string, string?> logged = record.StructuredState!.ToDictionary(pair => pair.Key, pair => pair.Value);
        Assert.Equal("ContactNeedsReply", record.Id.Name);
        Assert.Equal(LogLevel.Information, record.Level);
        Assert.Equal(Assert.Single(_storage.ContentFiles.Keys), logged["FileName"]);
        Assert.Equal(["FileName", "{OriginalFormat}"], logged.Keys.Order(StringComparer.Ordinal).ToList());
        Assert.DoesNotContain("Private words", record.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(AnyPhone, record.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailedSaveIsContactUnavailableAndLogsNoAlertEvent()
    {
        InvalidOperationException storageFailure = new("Storage is down.");
        _storage.Failure = storageFailure;

        ContactUnavailableException thrown = await Assert.ThrowsAsync<ContactUnavailableException>(() => _contact.SendAsync(Request(), [], Cancellation));

        Assert.Same(storageFailure, thrown.InnerException);
        Assert.Empty(_logger.Collector.GetSnapshot());
    }

    [Fact]
    public async Task ACancelledSaveIsNotContactUnavailable()
    {
        _storage.Failure = new OperationCanceledException();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _contact.SendAsync(Request(), [], Cancellation));
    }

    private static ContactRequest Request() => new(AnyPhone, "Made-up words.");
}

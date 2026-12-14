using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ThadTheBarber.Api.Features.Contact.Services;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.Contact.Endpoints;

public sealed class ContactEndpointsTests
{
    private const string AnyPhone = "+15550100163";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AMessageIs201WithItsIdAndIsSavedAsAFile()
    {
        FakeMediaStorage media = new();
        using ApiFactory api = new(media: media);
        using MultipartFormDataContent form = Form(AnyPhone, "Made-up question.");

        using HttpResponseMessage response = await api.CreateClient().PostAsync("/api/contact", form, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        string fileName = Assert.Single(media.ContentFiles.Keys);
        Assert.StartsWith("contact/", fileName, StringComparison.Ordinal);
        Assert.EndsWith($"-{body.GetProperty("id").GetGuid():N}.json", fileName, StringComparison.Ordinal);
        Assert.Empty(media.MediaFiles);
    }

    [Fact]
    public async Task PhotosAreSavedBesideTheMessageAndNamedInIt()
    {
        FakeMediaStorage media = new();
        using ApiFactory api = new(media: media);
        using MultipartFormDataContent form = Form(AnyPhone, "Made-up words.", ImageBytes.Jpeg, ImageBytes.Png);

        using HttpResponseMessage response = await api.CreateClient().PostAsync("/api/contact", form, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string messageName = Assert.Single(media.ContentFiles.Keys);
        string stem = messageName[..^".json".Length];
        Assert.Equal([$"{stem}-1.jpg", $"{stem}-2.png"], media.MediaFiles.Keys.Order().ToList());
        Assert.Equal("image/png", media.MediaFiles[$"{stem}-2.png"].ContentType);
        using JsonDocument file = JsonDocument.Parse(media.ContentFiles[messageName]);
        Assert.Equal(
            [$"{stem}-1.jpg", $"{stem}-2.png"],
            file.RootElement.GetProperty("images").EnumerateArray().Select(name => name.GetString()).ToList());
    }

    [Theory]
    [InlineData("", "Made-up words.", "Phone")]
    [InlineData("5550100163", "Made-up words.", "Phone")]
    [InlineData("+15550100163", "", "Message")]
    [InlineData("+15550100163", "   ", "Message")]
    public async Task ABadPhoneOrBlankMessageIsAValidationProblemAndSavesNothing(string phone, string message, string member)
    {
        FakeMediaStorage media = new();
        using ApiFactory api = new(media: media);
        using MultipartFormDataContent form = Form(phone, message, ImageBytes.Jpeg);

        using HttpResponseMessage response = await api.CreateClient().PostAsync("/api/contact", form, Cancellation);

        JsonElement problem = await ProblemAssert.IsProblemAsync(response, 400, "validation_failed");
        Assert.True(problem.GetProperty("errors").TryGetProperty(member, out JsonElement _));
        Assert.Empty(media.ContentFiles);
        Assert.Empty(media.MediaFiles);
    }

    [Fact]
    public async Task ATooLongMessageIsAValidationProblemAndOneAtTheLimitIsSaved()
    {
        using ApiFactory api = new();
        HttpClient client = api.CreateClient();
        using MultipartFormDataContent tooLong = Form(AnyPhone, new string('m', 2001));
        using MultipartFormDataContent atLimit = Form(AnyPhone, new string('m', 2000));

        using HttpResponseMessage rejected = await client.PostAsync("/api/contact", tooLong, Cancellation);
        using HttpResponseMessage saved = await client.PostAsync("/api/contact", atLimit, Cancellation);

        JsonElement problem = await ProblemAssert.IsProblemAsync(rejected, 400, "validation_failed");
        Assert.True(problem.GetProperty("errors").TryGetProperty("Message", out JsonElement _));
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
    }

    [Fact]
    public async Task AFileThatIsNotAPhotoIs400InvalidImageAndSavesNothing()
    {
        FakeMediaStorage media = new();
        using ApiFactory api = new(media: media);
        using MultipartFormDataContent form = Form(AnyPhone, "Made-up words.", ImageBytes.Jpeg, ImageBytes.Script);

        using HttpResponseMessage response = await api.CreateClient().PostAsync("/api/contact", form, Cancellation);

        await ProblemAssert.IsProblemAsync(response, 400, "invalid_image");
        Assert.Empty(media.ContentFiles);
        Assert.Empty(media.MediaFiles);
    }

    [Fact]
    public async Task MoreThanThreePhotosIs400InvalidImage()
    {
        using ApiFactory api = new();
        using MultipartFormDataContent form = Form(
            AnyPhone,
            "Made-up words.",
            ImageBytes.Jpeg,
            ImageBytes.Jpeg,
            ImageBytes.Jpeg,
            ImageBytes.Jpeg);

        using HttpResponseMessage response = await api.CreateClient().PostAsync("/api/contact", form, Cancellation);

        await ProblemAssert.IsProblemAsync(response, 400, "invalid_image");
    }

    [Fact]
    public async Task APhotoOverTheLimitIs400InvalidImageAndOneAtTheLimitIsSaved()
    {
        using ApiFactory api = new();
        HttpClient client = api.CreateClient();
        using MultipartFormDataContent over = Form(AnyPhone, "Made-up words.", Padded(ContactImages.MaxBytes + 1));
        using MultipartFormDataContent at = Form(AnyPhone, "Made-up words.", Padded(ContactImages.MaxBytes));

        using HttpResponseMessage rejected = await client.PostAsync("/api/contact", over, Cancellation);
        using HttpResponseMessage saved = await client.PostAsync("/api/contact", at, Cancellation);

        await ProblemAssert.IsProblemAsync(rejected, 400, "invalid_image");
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
    }

    [Fact]
    public async Task AJsonBodyIsRefusedAndSavesNothing()
    {
        FakeMediaStorage media = new();
        using ApiFactory api = new(media: media);

        using HttpResponseMessage response = await api.CreateClient().PostAsJsonAsync(
            "/api/contact",
            new { phone = AnyPhone, message = "Made-up words." },
            Cancellation);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Empty(media.ContentFiles);
    }

    [Fact]
    public async Task WithoutASessionTokenItIs401AndSavesNothing()
    {
        FakeMediaStorage media = new();
        using ApiFactory api = new(media: media);
        using MultipartFormDataContent form = Form(AnyPhone, "Made-up words.");

        using HttpResponseMessage response = await api.CreateClientWithoutToken().PostAsync("/api/contact", form, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(media.ContentFiles);
    }

    [Fact]
    public async Task WhenTheMessageCannotBeSavedItIs503ContactUnavailable()
    {
        using ApiFactory api = new(media: new FakeMediaStorage { Failure = new InvalidOperationException("Storage is down.") });
        using MultipartFormDataContent form = Form(AnyPhone, "Made-up words.", ImageBytes.Jpeg);

        using HttpResponseMessage response = await api.CreateClient().PostAsync("/api/contact", form, Cancellation);

        await ProblemAssert.IsProblemAsync(response, 503, "contact_unavailable");
    }

    /// <summary>The first bytes of a JPEG followed by zeros, <paramref name="length"/> long.</summary>
    private static byte[] Padded(int length)
    {
        byte[] bytes = new byte[length];
        ImageBytes.Jpeg.CopyTo(bytes, 0);
        return bytes;
    }

    private static MultipartFormDataContent Form(string phone, string message, params byte[][] photos)
    {
        MultipartFormDataContent form = new()
        {
            { new StringContent(phone), "phone" },
            { new StringContent(message), "message" },
        };
        foreach (byte[] photo in photos)
        {
            ByteArrayContent file = new(photo);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "images", "photo.bin");
        }

        return form;
    }
}

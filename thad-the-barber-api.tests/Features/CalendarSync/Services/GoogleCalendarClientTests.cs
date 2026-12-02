using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.CalendarSync.Configuration;
using ThadTheBarber.Api.Features.CalendarSync.Exceptions;
using ThadTheBarber.Api.Features.CalendarSync.Models;
using ThadTheBarber.Api.Features.CalendarSync.Services;

namespace ThadTheBarber.Api.Tests.Features.CalendarSync.Services;

/// <summary>Google's HTTP answers are faked; the requests the client sends are what is checked.</summary>
public sealed class GoogleCalendarClientTests : IDisposable
{
    private static readonly CalendarEvent calendarEvent = new(
        "abc123",
        "bk_test-0001ab",
        "Chris · Haircut",
        "Phone: +15550100147",
        DateTimeOffset.Parse("2026-10-07T13:30:00Z", System.Globalization.CultureInfo.InvariantCulture),
        DateTimeOffset.Parse("2026-10-07T14:00:00Z", System.Globalization.CultureInfo.InvariantCulture)
    );

    private readonly StubGoogle _http = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-10-06T15:10:00Z", System.Globalization.CultureInfo.InvariantCulture));

    public void Dispose() => _http.Dispose();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnEventThatExistsIsReplacedAndOneThatDoesntIsCreated()
    {
        _http.Statuses["PUT"] = HttpStatusCode.NotFound;

        await Client().UpsertEventAsync(calendarEvent, Cancellation);

        Assert.Equal(["PUT", "POST"], _http.Requests.Where(request => request.Path.Contains("/events", StringComparison.Ordinal)).Select(request => request.Method));
        Assert.Contains("\"squareBookingId\":\"bk_test-0001ab\"", _http.Requests[^1].Body, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"abc123\"", _http.Requests[^1].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAccessTokenIsReusedUntilItIsAboutToExpire()
    {
        GoogleCalendarClient client = Client();

        await client.DeleteEventAsync("abc123", Cancellation);
        await client.DeleteEventAsync("abc123", Cancellation);
        _time.Advance(TimeSpan.FromMinutes(59));
        await client.DeleteEventAsync("abc123", Cancellation);

        Assert.Equal(2, _http.Requests.Count(request => request.Path == "/token"));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Gone)]
    public async Task DeletingAnEventThatIsAlreadyGoneIsFine(HttpStatusCode status)
    {
        _http.Statuses["DELETE"] = status;

        await Client().DeleteEventAsync("abc123", Cancellation);

        Assert.Contains(_http.Requests, request => request.Method == "DELETE");
    }

    [Fact]
    public async Task AFailureCarriesTheStatusAndNothingGoogleSaid()
    {
        _http.Statuses["PUT"] = HttpStatusCode.InternalServerError;
        _http.Bodies["PUT"] = "details mentioning Chris Alvarez and +15550100147";

        GoogleCalendarRequestFailedException exception = await Assert.ThrowsAsync<GoogleCalendarRequestFailedException>(
            () => Client().UpsertEventAsync(calendarEvent, Cancellation));

        Assert.Equal(500, exception.StatusCode);
        Assert.DoesNotContain("Chris", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SharingAddsAReaderAndHasGoogleInviteThem()
    {
        await Client().ShareAsync("owner@example.com", Cancellation);

        RecordedGoogleRequest share = Assert.Single(_http.Requests, request => request.Path.EndsWith("/acl", StringComparison.Ordinal));
        Assert.Contains("sendNotifications=true", share.Query, StringComparison.Ordinal);
        Assert.Contains("\"role\":\"reader\"", share.Body, StringComparison.Ordinal);
        Assert.Contains("owner@example.com", share.Body, StringComparison.Ordinal);
    }

    private GoogleCalendarClient Client() => new(
        new HttpClient(_http),
        Options.Create(new GoogleCalendarSettings
        {
            CalendarId = "cal@example.com",
            ShopAccount = "shop@example.com",
            ClientId = "id",
            ClientSecret = "secret",
            RefreshToken = "token",
        }),
        _time
    );

    private sealed record RecordedGoogleRequest(string Method, string Path, string Query, string Body);

    private sealed class StubGoogle : HttpMessageHandler
    {
        public List<RecordedGoogleRequest> Requests { get; } = [];

        public Dictionary<string, HttpStatusCode> Statuses { get; } = [];

        public Dictionary<string, string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedGoogleRequest(request.Method.Method, request.RequestUri!.AbsolutePath.Replace("/token", "/token", StringComparison.Ordinal), request.RequestUri.Query, body));
            if (request.RequestUri.Host == "oauth2.googleapis.com")
            {
                Requests[^1] = Requests[^1] with { Path = "/token" };
                return Json(HttpStatusCode.OK, """{"access_token":"access-1","expires_in":3600}""");
            }

            HttpStatusCode status = Statuses.GetValueOrDefault(request.Method.Method, HttpStatusCode.OK);
            return Json(status, Bodies.GetValueOrDefault(request.Method.Method, "{}"));
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}

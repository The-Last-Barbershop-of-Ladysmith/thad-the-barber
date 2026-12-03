using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ThadTheBarber.Api.Features.Admin.Services;
using ThadTheBarber.Api.Features.CalendarSync.Services;
using ThadTheBarber.Api.Infrastructure.Storage.Services;
using ThadTheBarber.Api.Features.Session.Services;
using ThadTheBarber.Api.Recaptcha.Services;
using ThadTheBarber.Api.Square.Services;
using ThadTheBarber.Api.Twilio.Services;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.TestSupport;

/// <summary>
/// Hosts the API in a "Testing" environment with made-up origins, a fake Square service, a fake reCAPTCHA and an
/// in-memory session signing key, so tests never touch Azure, Square or Google. "Testing" is not Development (so
/// production middleware like HSTS runs) and not an Azure environment (so appsettings.Development.json /
/// appsettings.Test.json, and their Key Vault names, never load). Its clients send a valid session token, like the UI;
/// use <see cref="CreateClientWithoutToken"/> to call as a stranger.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string FrontendOrigin = "https://app.example.com";
    public const string CustomDomainOrigin = "https://www.example.com";

    /// <summary>A made-up Event Grid delivery key, accepted by <c>POST /api/webhooks/media</c>.</summary>
    public const string MediaWebhookKey = "made-up-media-webhook-key";

    /// <summary>32 made-up bytes, base64; the shortest key <c>ManageLinkSettingsValidator</c> accepts.</summary>
    public const string ManageLinkHmacKey = "dGVzdC1vbmx5LW1hbmFnZS1saW5rLWtleS0zMmJ5dGU=";

    private readonly string[] _origins;
    private readonly ISquareService _square;
    private readonly TimeProvider _time;
    private readonly FakeRecaptchaService _recaptcha;
    private readonly FakeMediaStorage _media;
    private readonly FakeTwilioVerifyService _twilio;

    public ApiFactory()
        : this(null, null, null, null, null, null)
    {
    }

    /// <param name="origins">The CORS allow-list; defaults to <see cref="FrontendOrigin"/> and <see cref="CustomDomainOrigin"/>.</param>
    /// <param name="square">
    /// Replaces Square for this host, cache included; defaults to a connected <see cref="FakeSquareService"/>.
    /// </param>
    /// <param name="time">Replaces the clock; defaults to the real one.</param>
    /// <param name="recaptcha">Replaces reCAPTCHA; defaults to a <see cref="FakeRecaptchaService"/> that passes everyone.</param>
    /// <param name="media">
    /// Replaces the storage account's gallery folder and content container; defaults to two photos and a valid
    /// reviews file.
    /// </param>
    internal ApiFactory(
        string[]? origins = null,
        ISquareService? square = null,
        TimeProvider? time = null,
        FakeRecaptchaService? recaptcha = null,
        FakeMediaStorage? media = null,
        FakeTwilioVerifyService? twilio = null)
    {
        _origins = origins ?? [FrontendOrigin, CustomDomainOrigin];
        _square = square ?? new FakeSquareService();
        _time = time ?? TimeProvider.System;
        _recaptcha = recaptcha ?? new FakeRecaptchaService();
        _media = media ?? CreateMediaWithReviews();
        _twilio = twilio ?? new FakeTwilioVerifyService();
    }

    public FakeSessionSigningKey SigningKey { get; } = new();

    /// <summary>The shop's Google calendar; see <see cref="FakeGoogleCalendarClient"/>.</summary>
    public FakeGoogleCalendarClient Google { get; } = new();

    /// <summary>The keys that "Google" signs ID tokens with; see <see cref="GoogleIdTokens"/>.</summary>
    public FakeGoogleSigningKeys GoogleKeys { get; } = new();

    /// <summary>This host with its logs collected; read them from <c>Services.GetFakeLogCollector()</c>.</summary>
    public WebApplicationFactory<Program> WithFakeLogging() =>
        WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddLogging(logging => logging.AddFakeLogging())));

    public HttpClient CreateClientWithoutToken()
    {
        HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            JwtBearerDefaults.AuthenticationScheme,
            SessionTokens.Create(SigningKey.Key)
        );
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Square:ApplicationId", SquareHarness.ApplicationId);
        builder.UseSetting("Square:WebhookNotificationUrl", SquareHarness.WebhookNotificationUrl);
        builder.UseSetting("Square:WebhookSignatureKey", SquareHarness.WebhookSignatureKey);
        builder.UseSetting("Recaptcha:ProjectId", "fake-project");
        builder.UseSetting("Recaptcha:SiteKey", "fake-site-key");
        builder.UseSetting("Recaptcha:ApiKey", "fake-api-key");
        builder.UseSetting("ManageLink:HmacKey", ManageLinkHmacKey);
        builder.UseSetting("Admin:GoogleClientId", AdminHarness.GoogleClientId);
        builder.UseSetting("Admin:AllowedEmails:0", AdminHarness.AllowedEmail);
        builder.UseSetting("MediaWebhook:Key", MediaWebhookKey);
        builder.UseSetting("GoogleCalendar:CalendarId", "fake-calendar-id");
        builder.UseSetting("GoogleCalendar:ShopAccount", "shop-calendar@example.com");
        builder.UseSetting("GoogleCalendar:ClientId", "fake-google-client");
        builder.UseSetting("GoogleCalendar:ClientSecret", "fake-google-secret");
        builder.UseSetting("GoogleCalendar:RefreshToken", "fake-google-refresh-token");
        builder.UseSetting("MediaStorage:AccountName", "fakeaccount");
        builder.UseSetting("MediaStorage:MediaContainerName", "media-fake");
        builder.UseSetting("MediaStorage:ContentContainerName", "content-fake");
        for (int i = 0; i < _origins.Length; i++)
        {
            builder.UseSetting($"Cors:AllowedOrigins:{i}", _origins[i]);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(_square);
            services.AddSingleton(_time);
            services.AddSingleton<IRecaptchaService>(_recaptcha);
            services.AddSingleton<ISessionSigningKey>(SigningKey);
            services.AddSingleton<IGoogleSigningKeys>(GoogleKeys);
            services.AddSingleton<IMediaStorage>(_media);
            services.AddSingleton<ITwilioVerifyService>(_twilio);
            services.AddSingleton<IGoogleCalendarClient>(Google);
        });
    }

    private static FakeMediaStorage CreateMediaWithReviews()
    {
        FakeMediaStorage media = new();
        media.ContentFiles["reviews.json"] = FakeReviewsFile.ValidBody;
        return media;
    }
}

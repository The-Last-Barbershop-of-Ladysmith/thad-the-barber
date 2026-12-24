using System.Text.Json;
using System.Text.Json.Serialization;
using ThadTheBarber.Api.Common.Exceptions;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.Admin.Configuration;
using ThadTheBarber.Api.Features.Admin.Endpoints;
using ThadTheBarber.Api.Features.AdminBookings.Configuration;
using ThadTheBarber.Api.Features.AdminBookings.Endpoints;
using ThadTheBarber.Api.Features.AdminTimeOff.Configuration;
using ThadTheBarber.Api.Features.AdminTimeOff.Endpoints;
using ThadTheBarber.Api.Features.Booking.Configuration;
using ThadTheBarber.Api.Features.CalendarSync.Configuration;
using ThadTheBarber.Api.Features.CalendarSync.Endpoints;
using ThadTheBarber.Api.Features.Contact.Configuration;
using ThadTheBarber.Api.Features.MarketingTexts.Configuration;
using ThadTheBarber.Api.Features.MarketingTexts.Endpoints;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Features.TextMessages.Endpoints;
using ThadTheBarber.Api.Features.Contact.Endpoints;
using ThadTheBarber.Api.Features.Booking.Endpoints;
using ThadTheBarber.Api.Features.Announcements.Configuration;
using ThadTheBarber.Api.Features.Announcements.Endpoints;
using ThadTheBarber.Api.Features.Gallery.Configuration;
using ThadTheBarber.Api.Features.Gallery.Endpoints;
using ThadTheBarber.Api.Features.Health.Configuration;
using ThadTheBarber.Api.Features.Health.Endpoints;
using ThadTheBarber.Api.Features.Media.Configuration;
using ThadTheBarber.Api.Features.Media.Endpoints;
using ThadTheBarber.Api.Features.Reviews.Configuration;
using ThadTheBarber.Api.Features.Reviews.Endpoints;
using ThadTheBarber.Api.Features.Session.Configuration;
using ThadTheBarber.Api.Features.Session.Endpoints;
using ThadTheBarber.Api.Features.Shop.Configuration;
using ThadTheBarber.Api.Features.Shop.Endpoints;
using ThadTheBarber.Api.Infrastructure.Auth.Configuration;
using ThadTheBarber.Api.Infrastructure.Cors.Configuration;
using ThadTheBarber.Api.Infrastructure.Headers.Middleware;
using ThadTheBarber.Api.Infrastructure.KeyVault.Configuration;
using ThadTheBarber.Api.Infrastructure.OpenApi.Transformers;
using ThadTheBarber.Api.Infrastructure.Problems.Configuration;
using ThadTheBarber.Api.Infrastructure.Storage.Middleware;
using ThadTheBarber.Api.Infrastructure.RateLimiting.Configuration;
using ThadTheBarber.Api.Infrastructure.Storage.Configuration;
using ThadTheBarber.Api.Infrastructure.Telemetry.Configuration;
using ThadTheBarber.Api.Recaptcha.Configuration;
using ThadTheBarber.Api.Square.Configuration;
using ThadTheBarber.Api.Square.Endpoints;
using ThadTheBarber.Api.Twilio.Configuration;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddKeyVaultIfConfigured(SquareSecrets.All);

builder.AddTelemetry();
// Most bodies are small, the largest being a webhook, capped in characters (UTF-8 takes up to 4 bytes per character);
// a photo upload raises it for its own endpoints (ImageUploadSizeLimit).
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = HttpRequestExtensions.MaxWebhookBodyLength * 4);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblems();
builder.Services.AddValidation();
builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
builder.Services.AddFrontendCors(builder.Configuration);
builder.Services.AddRateLimits(builder.Configuration);
builder.Services.AddSquareService(builder.Configuration);
builder.Services.AddRecaptcha(builder.Configuration);
builder.Services.AddTwilioVerify(builder.Configuration);
builder.Services.AddSessionTokens(builder.Configuration);
builder.Services.AddSessionBearerAuth();
builder.Services.AddAdmin(builder.Configuration);
builder.Services.AddHealth();
builder.Services.AddBooking(builder.Configuration);
builder.Services.AddAdminBookings();
builder.Services.AddAdminTimeOff();
builder.Services.AddCalendarSync(builder.Configuration);
builder.Services.AddReviews();
builder.Services.AddContact();
builder.Services.AddMarketingTexts();
builder.Services.AddTextMessages(builder.Configuration);
builder.Services.AddMediaStorage(builder.Configuration);
builder.Services.AddGallery();
builder.Services.AddAnnouncements();
builder.Services.AddShop();
builder.Services.AddMediaWebhook(builder.Configuration);
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecurityTransformer>();
    options.AddOperationTransformer<BearerSecurityTransformer>();
});
builder.Services.AddSwaggerGen();

WebApplication app = builder.Build();

// Every environment, so Square failures reach callers as ProblemDetails (dev included; the booking fallback needs them).
// .NET 10 stops logging exceptions an IExceptionHandler handles; Square failures should still be errors in telemetry,
// while ProblemExceptions are expected outcomes their handler logs itself.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    SuppressDiagnosticsCallback = context => context.Exception is ProblemException,
});
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseNoSniff();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseImageUploadSizeLimit();

RouteGroupBuilder api = app.MapGroup("/api").RequireAuthorization();
api.MapSessionEndpoints();
api.MapAdminEndpoints();
api.MapHealthEndpoints();
api.MapShopEndpoints();
api.MapReviewsEndpoints();
api.MapContactEndpoints();
api.MapMarketingTextsEndpoints();
api.MapGalleryEndpoints();
api.MapAdminGalleryEndpoints();
api.MapAnnouncementsEndpoints();
api.MapAdminAnnouncementsEndpoints();
api.MapAdminShopEndpoints();
api.MapBookingEndpoints();
api.MapAdminBookingsEndpoints();
api.MapAdminTimeOffEndpoints();
api.MapAdminCalendarEndpoints();
api.MapSquareWebhookEndpoints();
api.MapMediaWebhookEndpoints();
api.MapTwilioWebhookEndpoints();
api.MapAdminAnnouncementTextsEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi("/api/openapi/{documentName}.json");
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/api/openapi/v1.json", "Thad the Barber API");
        options.RoutePrefix = string.Empty;
    });
}

await app.RunAsync();

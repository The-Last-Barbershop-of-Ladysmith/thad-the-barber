using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.CalendarSync.Models;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.CalendarSync.Endpoints;

/// <summary>Square's booking webhooks and the owner's Link calendar panel; the shop's Google calendar is <see cref="FakeGoogleCalendarClient"/>.</summary>
public sealed class CalendarSyncEndpointsTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ASignedBookingCreatedNotificationPutsTheBookingOnTheCalendar()
    {
        (ApiFactory api, string bookingId) = await ApiWithBookingAsync();
        using (api)
        {
            using HttpResponseMessage response = await PostWebhookAsync(api, "booking.created", bookingId, "event-1");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(bookingId, Assert.Single(api.Google.Events.Values).SquareBookingId);
        }
    }

    [Fact]
    public async Task ADeliveredTwiceLeavesOneEventAndTheSecondCostsNoGoogleCall()
    {
        (ApiFactory api, string bookingId) = await ApiWithBookingAsync();
        using (api)
        {
            await PostWebhookAsync(api, "booking.created", bookingId, "event-1");
            await PostWebhookAsync(api, "booking.created", bookingId, "event-1");

            Assert.Single(api.Google.Events);
            Assert.Equal(1, api.Google.Upserts);
        }
    }

    [Fact]
    public async Task AnUpdatedNotificationForACancelledBookingRemovesTheEvent()
    {
        FakeSquareService square = new();
        using ApiFactory api = new(square: square);
        Appointment booking = await square.CreateBookingAsync(
            "CUSTOMER0TEST0000000000001",
            square.TimeSlots[^1],
            Guid.NewGuid().ToString(),
            Cancellation);
        await PostWebhookAsync(api, "booking.created", booking.Id, "event-1");
        await square.CancelBookingAsync(booking.Id, booking.Version, Cancellation);

        await PostWebhookAsync(api, "booking.updated", booking.Id, "event-2");

        Assert.Empty(api.Google.Events);
    }

    [Fact]
    public async Task AGoogleOutageStillAnswers200()
    {
        (ApiFactory api, string bookingId) = await ApiWithBookingAsync();
        using (api)
        {
            api.Google.FailureStatus = 503;

            using HttpResponseMessage response = await PostWebhookAsync(api, "booking.updated", bookingId, "event-2");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task ANotificationForAnotherKindOfEventTouchesNoCalendar()
    {
        (ApiFactory api, string bookingId) = await ApiWithBookingAsync();
        using (api)
        {
            await PostWebhookAsync(api, "customer.created", bookingId, "event-3");

            Assert.Equal(0, api.Google.Upserts + api.Google.Deletes);
        }
    }

    [Fact]
    public async Task OnlyTheOwnerSeesTheShopsAccountAndSharesTheCalendar()
    {
        using ApiFactory api = new();

        using HttpResponseMessage visitor = await api.CreateClient().GetAsync("/api/admin/calendar", Cancellation);
        using HttpResponseMessage owner = await AdminClient(api).GetAsync("/api/admin/calendar", Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, visitor.StatusCode);
        JsonElement body = await owner.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("shop-calendar@example.com", body.GetProperty("account").GetString());
        Assert.Equal("Thad the Barber", body.GetProperty("calendarName").GetString());
    }

    [Fact]
    public async Task SharingGivesTheOwnersGoogleAccountAccess()
    {
        using ApiFactory api = new();

        using HttpResponseMessage response = await AdminClient(api).PostAsJsonAsync("/api/admin/calendar/share", new CalendarShareRequest("owner@example.com"), Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["owner@example.com"], api.Google.Shared);
    }

    [Fact]
    public async Task ABadEmailIs400AndSharesNothing()
    {
        using ApiFactory api = new();

        using HttpResponseMessage response = await AdminClient(api).PostAsJsonAsync("/api/admin/calendar/share", new CalendarShareRequest("not-an-email"), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(api.Google.Shared);
    }

    [Fact]
    public async Task GoogleRefusingTheShareIs503CalendarUnavailable()
    {
        using ApiFactory api = new();
        api.Google.FailureStatus = 403;

        using HttpResponseMessage response = await AdminClient(api).PostAsJsonAsync("/api/admin/calendar/share", new CalendarShareRequest("owner@example.com"), Cancellation);

        await ProblemAssert.IsProblemAsync(response, 503, "calendar_unavailable");
    }

    private static async Task<(ApiFactory Api, string BookingId)> ApiWithBookingAsync()
    {
        FakeSquareService square = new();
        ApiFactory api = new(
            square: square,
            time: new FakeTimeProvider(DateTimeOffset.Parse("2026-10-06T15:10:00Z", System.Globalization.CultureInfo.InvariantCulture))
        );
        Appointment booking = await square.CreateBookingAsync(
            "CUSTOMER0TEST0000000000001",
            square.TimeSlots.Single(timeSlot => timeSlot.StartAt == DateTimeOffset.Parse("2026-10-07T13:30:00Z", System.Globalization.CultureInfo.InvariantCulture)),
            Guid.NewGuid().ToString(),
            Cancellation);
        square.Customers.Add(new SquareCustomer("CUSTOMER0TEST0000000000001", "Chris Alvarez", "+15550100142"));
        return (api, booking.Id);
    }

    private static async Task<HttpResponseMessage> PostWebhookAsync(ApiFactory api, string type, string bookingId, string eventId)
    {
        string body = $$$"""{"merchant_id":"FAKEMERCHANT01","type":"{{{type}}}","event_id":"{{{eventId}}}","data":{"type":"booking","id":"{{{bookingId}}}:0"}}""";
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/webhooks/square")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-square-hmacsha256-signature", SquareWebhooks.Sign(body));
        return await api.CreateClientWithoutToken().SendAsync(request, Cancellation);
    }

    private static HttpClient AdminClient(ApiFactory api)
    {
        HttpClient client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AdminTokens.Create(api.SigningKey.Key));
        return client;
    }
}

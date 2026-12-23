using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.AdminTimeOff.Endpoints;

/// <summary>The clock sits at 11:10 shop time (America/New_York) on 2026-10-06; every customer is made up.</summary>
public sealed class AdminTimeOffEndpointsTests
{
    private const string Now = "2026-10-06T15:10:00Z";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/admin/time-off")]
    [InlineData("/api/admin/time-off/cancel")]
    public async Task OnlyAnAdminSessionCanUseThem(string path)
    {
        using ApiFactory api = Api(new FakeSquareService());
        using HttpRequestMessage visitor = new(HttpMethod.Post, path);
        using HttpRequestMessage stranger = new(HttpMethod.Post, path);

        using HttpResponseMessage visitorResponse = await api.CreateClient().SendAsync(visitor, Cancellation);
        using HttpResponseMessage strangerResponse = await api.CreateClientWithoutToken().SendAsync(stranger, Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, visitorResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, strangerResponse.StatusCode);
    }

    [Fact]
    public async Task BlockingADayAnswers201WithTheBlocksAndNoCustomer()
    {
        FakeSquareService square = new();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/time-off", new { from = "2026-10-07", to = "2026-10-07" }, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        JsonElement blocked = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(square.Bookings.Count, blocked.GetArrayLength());
        JsonElement first = blocked[0];
        Assert.True(first.GetProperty("isTimeOff").GetBoolean());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("customer").ValueKind);
    }

    [Fact]
    public async Task ABookingInTheWayIs409WithItsCustomerAndNothingIsBlocked()
    {
        FakeSquareService square = new();
        square.Customers.Add(new SquareCustomer("C-RAMAN", "Dev Raman", "+15550100150"));
        await square.CreateBookingAsync(
            "C-RAMAN",
            square.TimeSlots.Single(timeSlot => timeSlot.StartAt == DateTimeOffset.Parse("2026-10-07T14:30:00Z", CultureInfo.InvariantCulture)),
            Guid.NewGuid().ToString(),
            Cancellation);
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/time-off", new { from = "2026-10-07", to = "2026-10-07" }, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("time_off_conflict", problem.GetProperty("code").GetString());
        JsonElement inTheWay = Assert.Single(problem.GetProperty("bookings").EnumerateArray());
        Assert.Equal("Dev Raman", inTheWay.GetProperty("customer").GetProperty("name").GetString());
        Assert.Single(square.Bookings);
    }

    [Theory]
    [InlineData("2026-10-08", "2026-10-07")]
    [InlineData("2026-10-07", "2026-12-01")]
    public async Task AnImpossibleRangeIs400(string from, string to)
    {
        using ApiFactory api = Api(new FakeSquareService());
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/time-off", new { from, to }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnblockingACustomersBookingIs409AndCancelsNothing()
    {
        FakeSquareService square = new();
        await square.CreateBookingAsync("C-RAMAN", square.TimeSlots[0], Guid.NewGuid().ToString(), Cancellation);
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/admin/time-off/cancel",
            new { bookingIds = new[] { square.Bookings[0].Appointment.Id } },
            Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("not_time_off", (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("code").GetString());
        Assert.False(square.Bookings[0].Appointment.IsCancelled);
    }

    [Fact]
    public async Task UnblockingTheBlocksIs204()
    {
        FakeSquareService square = new();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);
        await client.PostAsJsonAsync("/api/admin/time-off", new { from = "2026-10-07", to = "2026-10-07" }, Cancellation);

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/admin/time-off/cancel",
            new { bookingIds = square.Bookings.Select(held => held.Appointment.Id) },
            Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.All(square.Bookings, held => Assert.True(held.Appointment.IsCancelled));
    }

    private static ApiFactory Api(FakeSquareService square) => new(
        square: square,
        time: new FakeTimeProvider(DateTimeOffset.Parse(Now, CultureInfo.InvariantCulture))
    );

    private static HttpClient AdminClient(ApiFactory api)
    {
        HttpClient client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AdminTokens.Create(api.SigningKey.Key));
        return client;
    }
}

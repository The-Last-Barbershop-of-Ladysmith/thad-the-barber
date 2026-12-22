using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.AdminBookings.Endpoints;

/// <summary>The clock sits at 11:10 shop time (America/New_York) on 2026-10-06; every customer is made up.</summary>
public sealed class AdminBookingsEndpointsTests
{
    private const string Now = "2026-10-06T15:10:00Z";
    private const string OpenTime = "2026-10-07T13:30:00Z";
    private const string OtherOpenTime = "2026-10-08T14:00:00Z";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", "/api/admin/bookings?from=2026-10-06&to=2026-10-08")]
    [InlineData("GET", "/api/admin/customers?query=chris")]
    [InlineData("POST", "/api/admin/bookings")]
    [InlineData("POST", "/api/admin/bookings/bk_test-0001fk/move")]
    [InlineData("POST", "/api/admin/bookings/bk_test-0001fk/cancel")]
    [InlineData("POST", "/api/admin/bookings/bk_test-0001fk/text")]
    public async Task OnlyAnAdminSessionCanUseThem(string method, string path)
    {
        using ApiFactory api = Api(Square());
        using HttpRequestMessage visitor = new(new HttpMethod(method), path);
        using HttpRequestMessage stranger = new(new HttpMethod(method), path);

        using HttpResponseMessage visitorResponse = await api.CreateClient().SendAsync(visitor, Cancellation);
        using HttpResponseMessage strangerResponse = await api.CreateClientWithoutToken().SendAsync(stranger, Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, visitorResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, strangerResponse.StatusCode);
    }

    [Fact]
    public async Task AnAdminBookingIsMadeWithoutTheBotCheckOrTheAbuseLimits()
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square, recaptcha: new FakeRecaptchaService { Assessment = FakeRecaptchaService.Pass with { IsValid = false, Score = 0.0 } });
        using HttpClient client = AdminClient(api);

        List<DateTimeOffset> openTimes = [.. square.TimeSlots.Select(timeSlot => timeSlot.StartAt).Where(startAt => startAt >= DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)).Take(12)];
        foreach (DateTimeOffset startAt in openTimes)
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/bookings", Booking(startAt), Cancellation);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        Assert.Equal(12, square.Bookings.Count);
    }

    [Fact]
    public async Task BookingAnExistingCustomerAnswers201WithTheBookingAndNothingIsStored()
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/bookings", Booking(DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("2026-10-07T13:30:00+00:00", body.GetProperty("startAt").GetString());
        Assert.Equal("2026-10-07T14:00:00+00:00", body.GetProperty("endAt").GetString());
        Assert.True(body.GetProperty("canChange").GetBoolean());
        Assert.Equal("Chris Alvarez", body.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal("+15550100147", body.GetProperty("customer").GetProperty("phone").GetString());
    }

    [Fact]
    public async Task BookingANewCustomerCreatesThemWhenTheTimeIsOpen()
    {
        FakeSquareService square = Square();
        square.Customers.Clear();
        square.CustomerId = null;
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/admin/bookings",
            new
            {
                startAt = OpenTime,
                idempotencyKey = Guid.NewGuid(),
                newCustomer = new { name = "Dev  Raman", phone = "+15550100150" },
            },
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, square.CustomersCreated);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("Dev Raman", body.GetProperty("customer").GetProperty("name").GetString());
    }

    [Fact]
    public async Task ATakenTimeIs409SlotUnavailableAndTheCustomerStaysPicked()
    {
        FakeSquareService square = Square();
        await square.CreateBookingAsync("C-ELSEWHERE", square.TimeSlots.Single(timeSlot => timeSlot.StartAt == DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Guid.NewGuid().ToString(), Cancellation);
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/bookings", Booking(DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Cancellation);

        await ProblemAssert.IsProblemAsync(response, 409, "slot_unavailable");
        Assert.Single(square.Bookings);
    }

    [Fact]
    public async Task TextingAMissingBookingIs404()
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsync("/api/admin/bookings/bk_nobody/text", null, Cancellation);

        await ProblemAssert.IsProblemAsync(response, 404, "booking_not_found");
    }

    [Fact]
    public async Task TextingABookingWhileTextsAreOffIs503TextsUnavailable()
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);
        using HttpResponseMessage booked = await client.PostAsJsonAsync("/api/admin/bookings", Booking(DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Cancellation);
        string bookingId = (await booked.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("id").GetString()!;

        using HttpResponseMessage response = await client.PostAsync($"/api/admin/bookings/{bookingId}/text", null, Cancellation);

        await ProblemAssert.IsProblemAsync(response, 503, "texts_unavailable");
    }

    [Fact]
    public async Task AnUnknownCustomerIs404()
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/admin/bookings",
            new { startAt = OpenTime, idempotencyKey = Guid.NewGuid(), customerId = "NOBODY" },
            Cancellation);

        await ProblemAssert.IsProblemAsync(response, 404, "customer_not_found");
    }

    [Theory]
    [InlineData("""{"startAt":"2026-10-07T13:30:00Z","idempotencyKey":"3f2b1c1e-6a52-4f55-9d8b-6d7f1a2b3c4d"}""")]
    [InlineData("""{"startAt":"2026-10-07T13:30:00Z","idempotencyKey":"3f2b1c1e-6a52-4f55-9d8b-6d7f1a2b3c4d","customerId":"C-ALVAREZ-2","newCustomer":{"name":"Dev Raman","phone":"+15550100150"}}""")]
    [InlineData("""{"startAt":"2026-10-07T13:30:00Z","idempotencyKey":"3f2b1c1e-6a52-4f55-9d8b-6d7f1a2b3c4d","newCustomer":{"name":" a ","phone":"+15550100150"}}""")]
    [InlineData("""{"startAt":"2026-10-07T13:30:00Z","idempotencyKey":"3f2b1c1e-6a52-4f55-9d8b-6d7f1a2b3c4d","newCustomer":{"name":"Dev Raman","phone":"5550100150"}}""")]
    [InlineData("""{"idempotencyKey":"3f2b1c1e-6a52-4f55-9d8b-6d7f1a2b3c4d","customerId":"C-ALVAREZ-2"}""")]
    [InlineData("""{"startAt":"2026-10-07T13:30:00Z","customerId":"C-ALVAREZ-2"}""")]
    [InlineData("""{"startAt":"2026-10-07T13:30:00Z","idempotencyKey":"3f2b1c1e-6a52-4f55-9d8b-6d7f1a2b3c4d","customerId":"C-ALVAREZ-2","extra":1}""")]
    public async Task ABookingWithoutExactlyOneCustomerOrWithBadDetailsIs400(string json)
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);
        using StringContent content = new(json, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await client.PostAsync("/api/admin/bookings", content, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(square.Bookings);
        Assert.Equal(0, square.CustomersCreated);
    }

    [Fact]
    public async Task TheCalendarListsBookingsWithNamesAndPhonesForTheOwner()
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);
        await client.PostAsJsonAsync("/api/admin/bookings", Booking(DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Cancellation);

        using HttpResponseMessage response = await client.GetAsync("/api/admin/bookings?from=2026-10-06&to=2026-10-12", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        JsonElement bookings = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        JsonElement booking = Assert.Single(bookings.EnumerateArray());
        Assert.Equal("Chris Alvarez", booking.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal("+15550100147", booking.GetProperty("customer").GetProperty("phone").GetString());
    }

    [Theory]
    [InlineData("from=2026-10&to=2026-10-31", "from")]
    [InlineData("from=2026-10-01&to=31-10-2026", "to")]
    [InlineData("from=2026-10-02&to=2026-10-01", "to")]
    [InlineData("from=2026-10-01&to=2026-11-01", "to")]
    public async Task AMalformedOrTooLongRangeIs400ForTheField(string query, string field)
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.GetAsync($"/api/admin/bookings?{query}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task ThirtyOneDaysIsTheLongestRange()
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.GetAsync("/api/admin/bookings?from=2026-10-01&to=2026-10-31", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SquareBeingDownIs503ForTheCalendar()
    {
        FakeSquareService square = Square();
        square.ReadFailure = new HttpRequestException("Square is down.");
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage response = await client.GetAsync("/api/admin/bookings?from=2026-10-06&to=2026-10-12", Cancellation);

        await ProblemAssert.IsProblemAsync(response, 503, "square_unavailable");
    }

    [Fact]
    public async Task SearchingByNameAndByPhoneReturnsNameAndPhoneOnly()
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        JsonElement byName = await client.GetFromJsonAsync<JsonElement>("/api/admin/customers?query=chris%20%20alv", Cancellation);
        JsonElement byPhone = await client.GetFromJsonAsync<JsonElement>("/api/admin/customers?query=%28555%29%20010-0142", Cancellation);

        Assert.Equal(2, byName.GetArrayLength());
        JsonElement found = Assert.Single(byPhone.EnumerateArray());
        Assert.Equal(["id", "name", "phone"], found.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("+15550100142", found.GetProperty("phone").GetString());
    }

    [Fact]
    public async Task ABlankSearchFindsNobody()
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        JsonElement blank = await client.GetFromJsonAsync<JsonElement>("/api/admin/customers?query=", Cancellation);

        Assert.Equal(0, blank.GetArrayLength());
    }

    [Fact]
    public async Task ALongSearchIs400()
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage tooLong = await client.GetAsync($"/api/admin/customers?query={new string('a', 101)}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task MovingAnswersWithTheBookingAtItsNewTime()
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);
        using HttpResponseMessage created = await client.PostAsJsonAsync("/api/admin/bookings", Booking(DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Cancellation);
        string id = (await created.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("id").GetString()!;

        using HttpResponseMessage moved = await client.PostAsJsonAsync($"/api/admin/bookings/{id}/move", new { startAt = OtherOpenTime }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal("2026-10-08T14:00:00+00:00", (await moved.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("startAt").GetString());
    }

    [Fact]
    public async Task MovingToATimeOutsideTheBookingWindowIs409()
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);
        using HttpResponseMessage created = await client.PostAsJsonAsync("/api/admin/bookings", Booking(DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Cancellation);
        string id = (await created.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("id").GetString()!;

        using HttpResponseMessage refused = await client.PostAsJsonAsync($"/api/admin/bookings/{id}/move", new { startAt = "2026-10-07T03:00:00Z" }, Cancellation);

        await ProblemAssert.IsProblemAsync(refused, 409, "slot_unavailable");
    }

    [Fact]
    public async Task CancellingIs204AndItsTimeOpensUp()
    {
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using HttpClient client = AdminClient(api);
        using HttpResponseMessage created = await client.PostAsJsonAsync("/api/admin/bookings", Booking(DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture)), Cancellation);
        string id = (await created.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("id").GetString()!;

        using HttpResponseMessage cancelled = await client.PostAsync($"/api/admin/bookings/{id}/cancel", null, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Contains(square.TimeSlots, timeSlot => timeSlot.StartAt == DateTimeOffset.Parse(OpenTime, CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task CancellingAMissingBookingIs404()
    {
        using ApiFactory api = Api(Square());
        using HttpClient client = AdminClient(api);

        using HttpResponseMessage missing = await client.PostAsync("/api/admin/bookings/bk_nobody/cancel", null, Cancellation);

        await ProblemAssert.IsProblemAsync(missing, 404, "booking_not_found");
    }

    [Fact]
    public async Task NoCustomerDetailOrSearchQueryReachesTelemetry()
    {
        TelemetryCapture capture = new();
        FakeSquareService square = Square();
        using ApiFactory api = Api(square);
        using WebApplicationFactory<Program> host = capture.Attach(api);
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AdminTokens.Create(api.SigningKey.Key));
        ActivityTraceId traceId = ActivityTraceId.CreateRandom();
        using HttpRequestMessage search = new(HttpMethod.Get, "/api/admin/customers?query=Quillon%20Vey-Ashgrove");
        search.Headers.Add("traceparent", $"00-{traceId.ToHexString()}-{ActivitySpanId.CreateRandom().ToHexString()}-01");
        using HttpResponseMessage searched = await client.SendAsync(search, Cancellation);
        using HttpResponseMessage booked = await client.PostAsJsonAsync(
            "/api/admin/bookings",
            new
            {
                startAt = OpenTime,
                idempotencyKey = Guid.NewGuid(),
                newCustomer = new { name = "Quillon Vey-Ashgrove", phone = "+15550100163" },
            },
            Cancellation);
        await capture.WaitForSpanAsync(span => span.TraceId == traceId && span.Kind == ActivityKind.Server, Cancellation);

        Assert.Equal(HttpStatusCode.OK, searched.StatusCode);
        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
        Assert.DoesNotContain(capture.Texts, text => text.Contains("5550100163", StringComparison.Ordinal));
        Assert.DoesNotContain(capture.Texts, text => text.Contains("Quillon", StringComparison.Ordinal));
        Assert.DoesNotContain(capture.Texts, text => text.Contains("Ashgrove", StringComparison.Ordinal));
        Assert.DoesNotContain(capture.Texts, text => text.Contains("Alvarez", StringComparison.Ordinal));
    }

    private static object Booking(DateTimeOffset startAt) => new
    {
        startAt,
        idempotencyKey = Guid.NewGuid(),
        customerId = "C-ALVAREZ-2",
    };

    private static FakeSquareService Square()
    {
        FakeSquareService square = new();
        square.Customers.AddRange(
        [
            new SquareCustomer("C-ALVAREZ-1", "Chris  Alvarez", "+15550100142"),
            new SquareCustomer("C-ALVAREZ-2", "Chris Alvarez", "+15550100147"),
        ]);
        return square;
    }

    private static ApiFactory Api(FakeSquareService square, FakeRecaptchaService? recaptcha = null) => new(
        square: square,
        recaptcha: recaptcha,
        time: new FakeTimeProvider(DateTimeOffset.Parse(Now, CultureInfo.InvariantCulture))
    );

    private static HttpClient AdminClient(ApiFactory api)
    {
        HttpClient client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AdminTokens.Create(api.SigningKey.Key));
        return client;
    }
}

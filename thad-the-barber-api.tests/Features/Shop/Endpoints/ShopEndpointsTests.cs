using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.Shop.Endpoints;

public sealed class ShopEndpointsTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ShopReturnsTheLocationBookingProfileAndServiceLength()
    {
        using ApiFactory api = new();

        using HttpResponseMessage response = await api.CreateClient().GetAsync("/api/shop", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("+15550100199", body.GetProperty("phone").GetString());
        Assert.Equal("America/New_York", body.GetProperty("timeZone").GetString());
        Assert.Equal(3, body.GetProperty("hours").GetArrayLength());
        Assert.Equal(365, body.GetProperty("bookingSettings").GetProperty("maxAdvanceDays").GetInt32());
        Assert.Equal(30, body.GetProperty("bookingSettings").GetProperty("slotMinutes").GetInt32());
        Assert.Equal("Men's haircut", body.GetProperty("bookingSettings").GetProperty("serviceName").GetString());
    }

    [Fact]
    public async Task TheContactCardIsAVCardWithTheShopsNamePhoneAddressAndPhoto()
    {
        using ApiFactory api = new();

        using HttpResponseMessage response = await api.CreateClient().GetAsync("/api/shop/contact.vcf", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/vcard", response.Content.Headers.ContentType?.MediaType);
        string card = await response.Content.ReadAsStringAsync(Cancellation);
        string[] lines = card.Split("\r\n");
        Assert.Equal("BEGIN:VCARD", lines[0]);
        Assert.Equal("VERSION:3.0", lines[1]);
        Assert.Contains(lines, line => line.StartsWith("FN:", StringComparison.Ordinal));
        Assert.Contains("TEL;TYPE=WORK,VOICE:+15550100199", lines);
        Assert.Contains(lines, line => line.StartsWith("PHOTO;ENCODING=b;TYPE=PNG:", StringComparison.Ordinal));
        Assert.Equal(["END:VCARD", string.Empty], lines[^2..]);
        Assert.All(lines, line => Assert.True(line.Length <= 75, $"A line is {line.Length} characters."));
    }

    [Fact]
    public async Task ShopIs503WhenSquareIsDownAndNothingIsCached()
    {
        using ApiFactory api = new(square: new FakeSquareService
        {
            ReadFailure = new HttpRequestException("Square is down."),
        });

        using HttpResponseMessage response = await api.CreateClient().GetAsync("/api/shop", Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task ShopIs503WhenTheCatalogHasSeveralBookableServices()
    {
        using ApiFactory api = new(square: new FakeSquareService
        {
            BookableServices = FakeSquareService.TwoBookableServices,
        });

        using HttpResponseMessage response = await api.CreateClient().GetAsync("/api/shop", Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}

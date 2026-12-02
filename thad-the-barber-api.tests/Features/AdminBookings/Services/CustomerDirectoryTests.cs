using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.AdminBookings.Exceptions;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.AdminBookings.Services;

public sealed class CustomerDirectoryTests
{
    private readonly FakeSquareService _square = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-10-06T15:10:00Z", CultureInfo.InvariantCulture));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheListIsReadOnceWhileItIsKept()
    {
        _square.Customers.Add(new SquareCustomer("C1", "Dev Raman", "+15550100150"));
        CustomerDirectory directory = new(_square, _time);

        await directory.GetAllAsync(Cancellation);
        _time.Advance(CustomerDirectory.CacheFor - TimeSpan.FromSeconds(1));
        await directory.GetAllAsync(Cancellation);

        Assert.Equal(1, _square.CustomerListings);
    }

    [Fact]
    public async Task TheListIsReadAgainOnceItsTimeIsUp()
    {
        CustomerDirectory directory = new(_square, _time);
        await directory.GetAllAsync(Cancellation);
        _square.Customers.Add(new SquareCustomer("C2", "Jo Pennington", "+15550100164"));

        _time.Advance(CustomerDirectory.CacheFor);
        List<SquareCustomer> customers = await directory.GetAllAsync(Cancellation);

        Assert.Equal(2, _square.CustomerListings);
        Assert.Single(customers);
    }

    [Fact]
    public async Task ACustomerMissingFromTheKeptListIsLookedForInAFreshRead()
    {
        CustomerDirectory directory = new(_square, _time);
        await directory.GetAllAsync(Cancellation);
        _square.Customers.Add(new SquareCustomer("C3", "Beth Nakamura", "+15550100172"));

        SquareCustomer found = await directory.GetByIdAsync("C3", Cancellation);

        Assert.Equal("Beth Nakamura", found.Name);
        Assert.Equal(2, _square.CustomerListings);
    }

    [Fact]
    public async Task ACustomerSquareDoesntHaveIsNotFound()
    {
        CustomerDirectory directory = new(_square, _time);

        await Assert.ThrowsAsync<CustomerNotFoundException>(() => directory.GetByIdAsync("NOBODY", Cancellation));
    }

    [Fact]
    public async Task AFailedReadIsNotKept()
    {
        _square.ReadFailure = new InvalidOperationException("Square is down.");
        CustomerDirectory directory = new(_square, _time);
        await Assert.ThrowsAsync<InvalidOperationException>(() => directory.GetAllAsync(Cancellation));

        _square.ReadFailure = null;
        List<SquareCustomer> customers = await directory.GetAllAsync(Cancellation);

        Assert.Empty(customers);
        Assert.Equal(2, _square.CustomerListings);
    }

    [Fact]
    public async Task ForgettingMakesTheNextReadSeeNewCustomers()
    {
        CustomerDirectory directory = new(_square, _time);
        await directory.GetAllAsync(Cancellation);
        _square.Customers.Add(new SquareCustomer("C4", "Faye Oyelaran", "+15550100176"));

        directory.Forget();

        Assert.Single(await directory.GetAllAsync(Cancellation));
    }
}

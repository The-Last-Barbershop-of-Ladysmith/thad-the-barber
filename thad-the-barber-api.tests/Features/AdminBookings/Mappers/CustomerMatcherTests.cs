using ThadTheBarber.Api.Features.AdminBookings.Mappers;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Tests.Features.AdminBookings.Mappers;

/// <summary>Every customer here is made up; the list holds the edge cases a search has to survive.</summary>
public sealed class CustomerMatcherTests
{
    private static readonly List<SquareCustomer> customers =
    [
        new("C1", "Chris Alvarez", "+15550100142"),
        new("C2", "Chris Alvarez", "(555) 010-0147"),
        new("C3", "Marcus  Whitfield", "555-010-0188"),
        new("C4", "Dee Okonkwo-Reyes", "+15550100123"),
        new("C5", "Tomás Brandt", "5550100199"),
        new("C6", "Christine Alvarado", "+15550100143"),
        new("C7", "Cher", null),
        new("C8", "Time off", null, true),
    ];

    [Fact]
    public void ANamePrefixFindsEveryoneWhoseNameHoldsIt()
    {
        List<AdminCustomer> found = CustomerMatcher.Find(customers, "chris");

        Assert.Equal(["C1", "C2", "C6"], found.Select(customer => customer.Id));
    }

    [Fact]
    public void CustomersWhoShareANameAreAllKeptAndTheirPhonesTellThemApart()
    {
        List<AdminCustomer> found = CustomerMatcher.Find(customers, "Chris Alvarez");

        Assert.Equal(["+15550100142", "+15550100147"], found.Select(customer => customer.Phone));
    }

    [Theory]
    [InlineData("marcus whit")]
    [InlineData("  MARCUS    whit  ")]
    [InlineData("whitfield marcus")]
    public void ExtraSpacesCaseAndWordOrderDontMatter(string query) =>
        Assert.Equal("C3", Assert.Single(CustomerMatcher.Find(customers, query)).Id);

    [Theory]
    [InlineData("tomas")]
    [InlineData("TOMÁS")]
    [InlineData("tomás brandt")]
    public void AccentsAreIgnoredBothWays(string query) =>
        Assert.Equal("C5", Assert.Single(CustomerMatcher.Find(customers, query)).Id);

    [Theory]
    [InlineData("5550100142")]
    [InlineData("(555) 010-0142")]
    [InlineData("555.010.0142")]
    [InlineData("+1 555 010 0142")]
    public void TenDigitsMatchThePhoneHoweverItsWritten(string query) =>
        Assert.Equal("C1", Assert.Single(CustomerMatcher.Find(customers, query)).Id);

    [Fact]
    public void ACustomerWhosePhoneIsStoredWithPunctuationIsStillFound() =>
        Assert.Equal("C3", Assert.Single(CustomerMatcher.Find(customers, "5550100188")).Id);

    [Fact]
    public void SimilarPhonesDontMatchEachOther()
    {
        List<AdminCustomer> found = CustomerMatcher.Find(customers, "5550100143");

        Assert.Equal("C6", Assert.Single(found).Id);
    }

    [Theory]
    [InlineData("555010014")]
    [InlineData("55501001420")]
    [InlineData("555")]
    public void ADigitQueryOfAnyOtherLengthFindsNobody(string query) =>
        Assert.Empty(CustomerMatcher.Find(customers, query));

    [Fact]
    public void ALetterMakesItANameSearchEvenWithTenDigits() =>
        Assert.Empty(CustomerMatcher.Find(customers, "555010014x"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankQueryFindsNobody(string? query) =>
        Assert.Empty(CustomerMatcher.Find(customers, query));

    [Fact]
    public void AtMostTenAreReturnedAndTheOrderIsByName()
    {
        List<SquareCustomer> many = [.. Enumerable.Range(0, 25).Select(number => new SquareCustomer($"M{number:D2}", $"Sam Tester {(char)('Z' - number)}", null))];

        List<AdminCustomer> found = CustomerMatcher.Find(many, "sam");

        Assert.Equal(10, found.Count);
        Assert.Equal(found.Select(customer => customer.Name).Order(StringComparer.Ordinal), found.Select(customer => customer.Name));
    }

    [Fact]
    public void ACustomerWithoutAUsablePhoneHasNullAndNameFoundJustTheSame()
    {
        AdminCustomer cher = Assert.Single(CustomerMatcher.Find(customers, "cher"));

        Assert.Null(cher.Phone);
    }

    [Fact]
    public void ANameIsReturnedWithItsSpacesCollapsed() =>
        Assert.Equal("Marcus Whitfield", Assert.Single(CustomerMatcher.Find(customers, "marcus")).Name);
}

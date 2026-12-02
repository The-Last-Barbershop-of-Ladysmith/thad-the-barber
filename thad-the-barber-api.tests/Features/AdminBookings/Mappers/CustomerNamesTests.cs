using ThadTheBarber.Api.Features.AdminBookings.Mappers;

namespace ThadTheBarber.Api.Tests.Features.AdminBookings.Mappers;

public sealed class CustomerNamesTests
{
    [Theory]
    [InlineData("Marcus  Whitfield", "Marcus Whitfield")]
    [InlineData("  Jo \t Pennington\n", "Jo Pennington")]
    [InlineData(null, "")]
    public void ExtraSpacesAreCollapsed(string? name, string expected) =>
        Assert.Equal(expected, CustomerNames.Collapse(name));

    [Theory]
    [InlineData("Tomás Brandt", "tomas brandt")]
    [InlineData("DEE  Okonkwo-Reyes", "dee okonkwo-reyes")]
    [InlineData("Zoë Åkesson", "zoe akesson")]
    public void FoldingDropsAccentsCaseAndExtraSpaces(string name, string expected) =>
        Assert.Equal(expected, CustomerNames.Fold(name));
}

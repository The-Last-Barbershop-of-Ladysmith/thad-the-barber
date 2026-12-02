using ThadTheBarber.Api.Common.Extensions;

namespace ThadTheBarber.Api.Tests.Common.Extensions;

public sealed class PhoneNumbersTests
{
    [Theory]
    [InlineData("5550100142")]
    [InlineData("(555) 010-0142")]
    [InlineData("555.010.0142")]
    [InlineData("+1 555 010 0142")]
    [InlineData("+15550100142")]
    [InlineData("1-555-010-0142")]
    public void AUsNumberWrittenAnyWayHasItsTenDigits(string phone)
    {
        Assert.Equal("5550100142", PhoneNumbers.ToTenDigits(phone));
        Assert.Equal("+15550100142", PhoneNumbers.ToE164(phone));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("555010014")]
    [InlineData("55501001423")]
    [InlineData("+44 20 7946 0958")]
    [InlineData("2-555-010-0142")]
    public void AnythingElseHasNone(string? phone)
    {
        Assert.Null(PhoneNumbers.ToTenDigits(phone));
        Assert.Null(PhoneNumbers.ToE164(phone));
    }
}

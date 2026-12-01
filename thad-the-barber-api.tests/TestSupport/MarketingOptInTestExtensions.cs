using ThadTheBarber.Api.Features.MarketingTexts.Services;

namespace ThadTheBarber.Api.Tests.TestSupport;

public static class MarketingOptInTestExtensions
{
    /// <summary>A sign-up that has been confirmed, like a phone that replied YES: an active subscriber.</summary>
    public static async Task ConfirmedSignUpAsync(this MarketingOptInService optIns, string phone, CancellationToken cancellationToken)
    {
        await optIns.SignUpAsync(phone, cancellationToken);
        await optIns.OptInAgainAsync(phone, cancellationToken);
    }
}

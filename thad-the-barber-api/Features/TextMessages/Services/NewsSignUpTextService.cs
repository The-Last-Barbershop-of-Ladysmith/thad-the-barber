using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.MarketingTexts.Models;
using ThadTheBarber.Api.Features.MarketingTexts.Services;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Features.TextMessages.Models;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>
/// A news-texts sign-up, from the booking form or the sign-up form: it lists the phone as pending and texts it once to
/// reply YES, which is what makes it active (<see cref="MarketingOptInService.OptInAgainAsync"/>). A text that can't be
/// sent is logged and never undoes the sign-up or the booking it came with.
/// </summary>
public sealed partial class NewsSignUpTextService(
    MarketingOptInService optIns,
    ISquareService square,
    TextMessageSender sender,
    IOptions<TextMessagesSettings> settings,
    ILogger<NewsSignUpTextService> logger)
{
    public async Task SignUpFromBookingAsync(string phone, CancellationToken cancellationToken) =>
        await AskToConfirmAsync(phone, await optIns.AddAsync(phone, MarketingOptInSource.Booking, cancellationToken), cancellationToken);

    public async Task SignUpAsync(string phone, CancellationToken cancellationToken) =>
        await AskToConfirmAsync(phone, await optIns.SignUpAsync(phone, cancellationToken), cancellationToken);

    private async Task AskToConfirmAsync(string phone, DateTimeOffset? pendingSince, CancellationToken cancellationToken)
    {
        if (pendingSince is null || !settings.Value.IsEnabled)
        {
            return;
        }

        try
        {
            ShopDetails shop = await square.GetShopDetailsAsync(cancellationToken);
            string hash = MarketingOptInService.HashFor(phone);
            await sender.SendOnceAsync(
                TextKind.NewsConfirmation,
                TextBlobNames.NewsConfirmation(hash, pendingSince.Value),
                hash,
                phone,
                NewsTextMessages.ConfirmationRequest(shop.Name),
                cancellationToken
            );
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotHandled(logger, exception);
        }
    }

    [LoggerMessage(EventName = "NewsConfirmationNotHandled", Level = LogLevel.Error, Message = "The text asking a news sign-up to confirm couldn't be handled.")]
    private static partial void LogNotHandled(ILogger logger, Exception exception);
}

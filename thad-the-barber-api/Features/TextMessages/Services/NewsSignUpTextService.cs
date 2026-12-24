using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.MarketingTexts.Models;
using ThadTheBarber.Api.Features.MarketingTexts.Services;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Features.TextMessages.Models;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>
/// A news-texts sign-up, from the booking form or the sign-up form: it lists the phone and texts it a welcome once, which
/// says how to stop. A phone that is already listed is texted that it is, every time it signs up again (the page answers
/// the same either way, so it never tells a stranger who is on the list). A text that can't be sent is logged and never
/// undoes the sign-up or the booking it came with.
/// </summary>
public sealed partial class NewsSignUpTextService(
    MarketingOptInService optIns,
    ISquareService square,
    TextMessageSender sender,
    IOptions<TextMessagesSettings> settings,
    ILogger<NewsSignUpTextService> logger)
{
    public async Task SignUpFromBookingAsync(string phone, CancellationToken cancellationToken) =>
        await SendSignUpReplyAsync(phone, await optIns.AddAsync(phone, MarketingOptInSource.Booking, cancellationToken), cancellationToken);

    public async Task SignUpAsync(string phone, CancellationToken cancellationToken) =>
        await SendSignUpReplyAsync(phone, await optIns.SignUpAsync(phone, cancellationToken), cancellationToken);

    private async Task SendSignUpReplyAsync(string phone, DateTimeOffset? listedAt, CancellationToken cancellationToken)
    {
        if (!settings.Value.IsEnabled)
        {
            return;
        }

        try
        {
            ShopDetails shop = await square.GetShopDetailsAsync(cancellationToken);
            string hash = MarketingOptInService.HashFor(phone);
            if (listedAt is null)
            {
                await sender.TrySendAsync(TextKind.NewsAlreadyListed, hash, phone, NewsTextMessages.AlreadyListed(shop.Name), cancellationToken);
                return;
            }

            await sender.SendOnceAsync(
                TextKind.NewsConfirmation,
                TextBlobNames.NewsConfirmation(hash, listedAt.Value),
                hash,
                phone,
                NewsTextMessages.Welcome(shop.Name),
                cancellationToken
            );
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotHandled(logger, exception);
        }
    }

    [LoggerMessage(EventName = "NewsConfirmationNotHandled", Level = LogLevel.Error, Message = "The welcome text for a news sign-up couldn't be handled.")]
    private static partial void LogNotHandled(ILogger logger, Exception exception);
}

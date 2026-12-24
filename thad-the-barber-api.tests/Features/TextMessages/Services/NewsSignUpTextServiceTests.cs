using ThadTheBarber.Api.Features.MarketingTexts.Models;
using ThadTheBarber.Api.Features.MarketingTexts.Services;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;
using ThadTheBarber.Api.Twilio.Exceptions;

namespace ThadTheBarber.Api.Tests.Features.TextMessages.Services;

public sealed class NewsSignUpTextServiceTests
{
    private const string Phone = "+15550100164";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ANewSignUpIsListedAndTextedAWelcomeOnce()
    {
        TextHarness texts = TextHarness.Create();

        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        FakeTwilioMessageService.SentText text = Assert.Single(texts.Twilio.Sent);
        Assert.Equal(Phone, text.Phone);
        Assert.StartsWith("O'Neil & Søn Barbershop: you're signed up", text.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("YES", text.Body, StringComparison.Ordinal);
        Assert.Contains("Reply STOP to opt out, HELP for help.", text.Body, StringComparison.Ordinal);
        Assert.Single(await texts.OptIns.ListActiveAsync(Cancellation));
    }

    [Fact]
    public async Task ASignUpFromABookingIsTextedTheSameWay()
    {
        TextHarness texts = TextHarness.Create();

        await texts.NewsSignUps.SignUpFromBookingAsync(Phone, Cancellation);

        Assert.Single(texts.Twilio.Sent);
        Assert.Single(await texts.OptIns.ListActiveAsync(Cancellation));
    }

    [Fact]
    public async Task SigningUpAgainWhileListedIsTextedThatItIsAlreadyListedEveryTime()
    {
        TextHarness texts = TextHarness.Create();
        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);
        await texts.NewsSignUps.SignUpFromBookingAsync(Phone, Cancellation);

        Assert.Equal(3, texts.Twilio.Sent.Count);
        Assert.All(texts.Twilio.Sent.Skip(1), (FakeTwilioMessageService.SentText text) =>
        {
            Assert.Equal(Phone, text.Phone);
            Assert.Contains("already signed up", text.Body, StringComparison.Ordinal);
            Assert.Contains("Reply STOP to opt out, HELP for help.", text.Body, StringComparison.Ordinal);
        });
        Assert.Single(await texts.OptIns.ListActiveAsync(Cancellation));
    }

    [Fact]
    public async Task ASignUpThatIsAlreadyListedGetsNoWelcomeEvenIfTheFirstOneNeverWentOut()
    {
        TextHarness texts = TextHarness.Create();
        texts.Twilio.Failure = new TwilioRequestFailedException(400, 21211);
        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);
        texts.Twilio.Failure = null;

        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        FakeTwilioMessageService.SentText text = Assert.Single(texts.Twilio.Sent);
        Assert.Contains("already signed up", text.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("you're signed up", text.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhileTextsAreOffASignUpThatIsAlreadyListedIsNotTexted()
    {
        TextHarness texts = TextHarness.Disabled();
        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        Assert.Empty(texts.Twilio.Sent);
    }

    [Fact]
    public async Task SigningUpAgainAfterOptingOutIsTextedAgain()
    {
        TextHarness texts = TextHarness.Create();
        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);
        await texts.OptIns.OptOutAsync(Phone, Cancellation);
        texts.Time.Advance(TimeSpan.FromDays(2));

        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        Assert.Equal(2, texts.Twilio.Sent.Count);
    }

    [Fact]
    public async Task WhileTextsAreOffASignUpIsStillListedAndNothingIsSent()
    {
        TextHarness texts = TextHarness.Disabled();

        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Contains(MarketingOptInService.BlobNameFor(Phone), texts.Storage.ContentFiles.Keys);
        Assert.Single(await texts.OptIns.ListActiveAsync(Cancellation));
    }

    [Fact]
    public async Task ATextThatCantBeSentNeverFailsTheSignUp()
    {
        TextHarness texts = TextHarness.Create();
        texts.Twilio.Failure = new TwilioRequestFailedException(400, 21211);

        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Contains(MarketingOptInService.BlobNameFor(Phone), texts.Storage.ContentFiles.Keys);
    }

    [Fact]
    public async Task APhoneThatOptedOutAndRepliesYesIsListedAgain()
    {
        TextHarness texts = TextHarness.Create();
        await texts.NewsSignUps.SignUpAsync(Phone, Cancellation);
        await texts.OptIns.OptOutAsync(Phone, Cancellation);

        bool isListed = await texts.OptIns.OptInAgainAsync(Phone, Cancellation);

        Assert.True(isListed);
        MarketingOptIn optIn = Assert.Single(await texts.OptIns.ListActiveAsync(Cancellation));
        Assert.Equal(Phone, optIn.Phone);
    }
}

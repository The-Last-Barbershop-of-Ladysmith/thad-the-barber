namespace ThadTheBarber.Api.Features.TextMessages.Models;

/// <summary>What a customer's reply to the shop's number asks for.</summary>
public enum TwilioReply
{
    None,
    Stop,
    Start,

    /// <summary>NEWSOFF: leave the shop news and keep the booking texts, which STOP can't do.</summary>
    NewsOff,
    Help,
}

namespace ThadTheBarber.Api.Features.TextMessages.Services;

/// <summary>The wording of the news texts' confirmation. It says how to confirm, how often, the rates, and how to stop and get help.</summary>
public static class NewsTextMessages
{
    public static string ConfirmationRequest(string shopName) =>
        $"{shopName}: reply YES to get shop news by text, up to 4 a month. Msg&data rates may apply. Reply STOP to opt out, HELP for help.";

    public static string NewsOffReply(string shopName) =>
        $"{shopName}: you won't get shop news texts any more. Your booking texts continue. Reply STOP to end all texts, HELP for help.";
}

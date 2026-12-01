using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Features.TextMessages.Configuration;
using ThadTheBarber.Api.Features.Shop.Mappers;
using ThadTheBarber.Api.Features.Shop.Models;
using ThadTheBarber.Api.Features.Shop.Services;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.Shop.Endpoints;

public static class ShopEndpoints
{
    public static IEndpointRouteBuilder MapShopEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/shop", GetShopAsync)
            .AllowAnonymous()
            .WithName("GetShop")
            .WithTags("Shop");
        api.MapGet("/shop/contact.vcf", GetContactCardAsync)
            .AllowAnonymous()
            .WithName("GetShopContactCard")
            .WithTags("Shop");
        return api;
    }

    /// <summary>The shop as a contact card to save, which a customer opens from a link in the booking text.</summary>
    internal static async Task<FileContentHttpResult> GetContactCardAsync(
        ISquareService square,
        IOptions<TextMessagesSettings> textSettings,
        CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        string card = ShopContactCard.Build(shopDetails, textSettings.Value.SiteUrl);
        return TypedResults.File(Encoding.UTF8.GetBytes(card), "text/vcard; charset=utf-8", "contact.vcf");
    }

    internal static async Task<Ok<ShopInfo>> GetShopAsync(
        ISquareService square,
        BookableServiceResolver resolver,
        ShopContentService content,
        CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        BookingProfile bookingProfile = await square.GetBookingProfileAsync(shopDetails.LocationId, cancellationToken);
        BookableService bookableService = await resolver.ResolveAsync(cancellationToken);
        ShopNoticeSettings notice = await content.GetAsync(cancellationToken);

        return TypedResults.Ok(shopDetails.ToShopInfoDto(bookingProfile, bookableService, notice));
    }
}

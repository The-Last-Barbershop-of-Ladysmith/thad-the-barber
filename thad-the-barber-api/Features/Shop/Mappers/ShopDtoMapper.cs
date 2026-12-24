using ThadTheBarber.Api.Features.Shop.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.Shop.Mappers;

public static class ShopDtoMapper
{
    public static ShopInfo ToShopInfoDto(
        this ShopDetails shopDetails,
        BookingProfile bookingProfile,
        BookableService bookableService,
        ShopNoticeSettings notice)
    {
        return new ShopInfo(
            shopDetails.Name,
            shopDetails.LocationName,
            shopDetails.Phone,
            shopDetails.TimeZone,
            bookingProfile.SquareBookingSiteUrl,
            new Address(
                shopDetails.Address.Street,
                shopDetails.Address.City,
                shopDetails.Address.State,
                shopDetails.Address.PostalCode
            ),
            notice.IsNoticeShown ? notice.Notice ?? shopDetails.Description : null,
            shopDetails.InstagramUsername,
            shopDetails.FacebookUrl,
            [.. shopDetails.Hours.Select(openingPeriod => new OpeningHours(
                openingPeriod.Day,
                openingPeriod.Opens,
                openingPeriod.Closes
            ))],
            new BookingSettings(
                (int)bookingProfile.MinimumNotice.TotalMinutes,
                (int)bookingProfile.MaximumAdvance.TotalDays,
                (int)bookableService.Duration.TotalMinutes,
                bookableService.Name,
                bookingProfile.CanCustomersCancel
            )
        );
    }
}

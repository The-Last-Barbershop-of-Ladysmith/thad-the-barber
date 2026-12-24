import { MemoizedSelector, createFeature, createSelector } from '@ngrx/store';
import { SHOP_FALLBACK } from '../../../core/config/shop-info';
import { BookingSettings } from '../models/booking-settings.model';
import { PhoneLinks } from '../../../shared/models/phone-links.model';
import { ShopAddress } from '../models/shop-address.model';
import { ShopInfo } from '../models/shop-info.model';
import { ShopOpeningHours } from '../models/shop-opening-hours.model';
import { SocialLink } from '../models/social-link.model';
import { FeatureSelectors } from '../../../shared/models/ngrx.models';
import { toPhoneLinks } from '../../../shared/utils/phone.utils';
import { isLoading } from '../../../shared/utils/request.utils';
import { shopReducer } from './shop.reducer';
import { ShopState } from './shop.state';

/** Selectors derived from the generated ones; exposed on `shopFeature` alongside them. */
// eslint-disable-next-line @typescript-eslint/consistent-type-definitions -- extraSelectors needs a type alias.
export type ShopExtraSelectors = {
  selectShopName: MemoizedSelector<object, string>;
  selectVenueName: MemoizedSelector<object, string | null>;
  selectBookingPlace: MemoizedSelector<object, string>;
  selectPhoneLinks: MemoizedSelector<object, PhoneLinks>;
  selectBookingUrl: MemoizedSelector<object, string>;
  selectAddress: MemoizedSelector<object, ShopAddress | null>;
  selectAddressLine: MemoizedSelector<object, string | null>;
  selectNotice: MemoizedSelector<object, string | null>;
  selectDirectionsUrl: MemoizedSelector<object, string | null>;
  selectTimeZone: MemoizedSelector<object, string | null>;
  selectOpeningHours: MemoizedSelector<object, ShopOpeningHours[]>;
  selectSocialLinks: MemoizedSelector<object, SocialLink[]>;
  selectBookingSettings: MemoizedSelector<object, BookingSettings | null>;
  selectIsLoading: MemoizedSelector<object, boolean>;
};

/** Store key for this slice; also names its localStorage entry (`ttb-shop`). */
export const shopFeatureKey: 'shop' = 'shop' as const;

/**
 * The shop's details from `GET /api/shop`, registered at bootstrap because the header and footer show them on every
 * page. Until the shop loads, the name, phone and Square booking URL come from `SHOP_FALLBACK`, and the rest is empty.
 */
// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the Feature type.
export const shopFeature = createFeature({
  name: shopFeatureKey,
  reducer: shopReducer,
  extraSelectors: ({ selectShopInfo, selectLoadStatus }: FeatureSelectors<ShopState>): ShopExtraSelectors => ({
    selectShopName: createSelector(
      selectShopInfo,
      (shopInfo: ShopInfo | null): string => (shopInfo ?? SHOP_FALLBACK).name,
    ),
    selectVenueName: createSelector(
      selectShopInfo,
      toVenueName,
    ),
    selectBookingPlace: createSelector(
      selectShopInfo,
      toBookingPlace,
    ),
    selectPhoneLinks: createSelector(
      selectShopInfo,
      (shopInfo: ShopInfo | null): PhoneLinks => toPhoneLinks((shopInfo ?? SHOP_FALLBACK).phone),
    ),
    selectBookingUrl: createSelector(
      selectShopInfo,
      (shopInfo: ShopInfo | null): string => shopInfo?.squareBookingSiteUrl ?? SHOP_FALLBACK.squareBookingSiteUrl,
    ),
    selectAddress: createSelector(
      selectShopInfo,
      (shopInfo: ShopInfo | null): ShopAddress | null => shopInfo?.address ?? null,
    ),
    selectAddressLine: createSelector(
      selectShopInfo,
      toShopAddressLine,
    ),
    selectNotice: createSelector(
      selectShopInfo,
      toShopNotice,
    ),
    selectDirectionsUrl: createSelector(
      selectShopInfo,
      toDirectionsUrl,
    ),
    selectTimeZone: createSelector(
      selectShopInfo,
      (shopInfo: ShopInfo | null): string | null => shopInfo?.timeZone ?? null,
    ),
    selectOpeningHours: createSelector(
      selectShopInfo,
      (shopInfo: ShopInfo | null): ShopOpeningHours[] => shopInfo?.hours ?? [],
    ),
    selectSocialLinks: createSelector(
      selectShopInfo,
      toSocialLinks,
    ),
    selectBookingSettings: createSelector(
      selectShopInfo,
      (shopInfo: ShopInfo | null): BookingSettings | null => shopInfo?.bookingSettings ?? null,
    ),
    selectIsLoading: createSelector(
      selectLoadStatus,
      isLoading,
    ),
  }),
});

/** The Square location's name, when it says more than the business name already does. */
function toVenueName(shopInfo: ShopInfo | null): string | null {
  const venueName: string = shopInfo?.locationName?.trim() ?? '';
  const isInShopName: boolean = shopInfo?.name.toLowerCase().includes(venueName.toLowerCase()) ?? true;
  return venueName === '' || isInShopName ? null : venueName;
}

/** "Made-Up Fades at Pretend Parlor", or the business name alone. */
function toBookingPlace(shopInfo: ShopInfo | null): string {
  const venueName: string | null = toVenueName(shopInfo);
  const shopName: string = (shopInfo ?? SHOP_FALLBACK).name;
  return venueName === null ? shopName : `${shopName} at ${venueName}`;
}

function toDirectionsUrl(shopInfo: ShopInfo | null): string | null {
  if (!shopInfo) {
    return null;
  }
  return `https://www.google.com/maps/dir/?api=1&destination=${toMapQuery(shopInfo.address)}`;
}

/** "12 Pretend Pl, Faketown, HI 96999-0001" */
function toAddressLine({
  street,
  city,
  state,
  postalCode,
}: ShopAddress): string {
  return `${street}, ${city}, ${state} ${postalCode}`;
}

function toShopAddressLine(shopInfo: ShopInfo | null): string | null {
  return shopInfo ? toAddressLine(shopInfo.address) : null;
}

/** Square's location description; a blank one counts as none. */
function toShopNotice(shopInfo: ShopInfo | null): string | null {
  const notice: string = shopInfo?.notice?.trim() ?? '';
  if (notice === '') {
    return null;
  }
  return notice;
}

/** The address line, encoded for a Google Maps query. */
function toMapQuery(address: ShopAddress): string {
  return encodeURIComponent(toAddressLine(address));
}

/** Only the profiles Square has. */
function toSocialLinks(shopInfo: ShopInfo | null): SocialLink[] {
  const links: SocialLink[] = [];
  if (shopInfo?.instagramUsername) {
    links.push({
      label: 'Instagram',
      icon: 'pi pi-instagram',
      href: `https://www.instagram.com/${encodeURIComponent(shopInfo.instagramUsername)}/`,
    });
  }
  if (shopInfo?.facebookUrl) {
    links.push({
      label: 'Facebook',
      icon: 'pi pi-facebook',
      href: shopInfo.facebookUrl,
    });
  }
  return links;
}

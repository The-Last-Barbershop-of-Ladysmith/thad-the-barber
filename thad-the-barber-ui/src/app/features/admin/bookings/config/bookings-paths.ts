/** The router path of the admin Bookings page. */
export const BOOKINGS_PATH: string = '/admin/bookings';

/** How many customers a search shows; the API returns at most this many. */
export const MAX_CUSTOMER_RESULTS: number = 10;

/** The phone a new customer needs: US, 10 digits (BR-09). */
export const PHONE_DIGITS: number = 10;

/** The shortest name a new customer can have (BR-09). */
export const MIN_NAME_LENGTH: number = 2;

/** Days with fewer open times than this are marked as filling up (BR-15). */
export const FILLING_UP_BELOW: number = 5;

/** A phone's width is under this when the calendar uses its phone layout: bottom sheets, a full week, one-letter weekdays. */
export const PHONE_BREAKPOINT_PX: number = 640;

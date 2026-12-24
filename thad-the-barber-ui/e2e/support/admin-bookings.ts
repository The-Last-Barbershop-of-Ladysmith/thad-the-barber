import { Page, Route } from '@playwright/test';
import { AdminBookingRequestDto } from '../../src/app/features/admin/bookings/dtos/admin-booking-request.dto';
import { AdminBookingDto } from '../../src/app/features/admin/bookings/dtos/admin-booking.dto';
import { AdminCalendarDto } from '../../src/app/features/admin/bookings/dtos/admin-calendar.dto';
import { AdminCustomerDto } from '../../src/app/features/admin/bookings/dtos/admin-customer.dto';
import { TimeOffCancelRequestDto } from '../../src/app/features/admin/bookings/dtos/time-off-cancel-request.dto';
import { TimeOffRequestDto } from '../../src/app/features/admin/bookings/dtos/time-off-request.dto';
import { AvailableDay } from '../../src/app/features/booking/dtos/available-day.dto';
import { TEST_SHOP } from '../../src/testing/test-shop';
import { servedEnvironment } from './served-environment';

const BASE: string = servedEnvironment.apiBaseUrl;
export const ADMIN_BOOKINGS_URL: string = `${BASE}/admin/bookings`;
export const ADMIN_CUSTOMERS_URL: string = `${BASE}/admin/customers`;
export const ADMIN_CALENDAR_URL: string = `${BASE}/admin/calendar`;
export const ADMIN_TIME_OFF_URL: string = `${BASE}/admin/time-off`;
export const AVAILABILITY_URL: string = `${BASE}/bookings/availability`;

const DAY_MS: number = 86_400_000;
const SLOT_MS: number = 30 * 60_000;

let nowMs: number | null = null;

/** Pins "now" for the mocked answers, so a screenshot run lands on the same day as the page's own pinned clock. */
export function pinMockNow(instant: number | null): void {
  nowMs = instant;
}

function now(): number {
  return nowMs ?? Date.now();
}

/** What a mocked booking attempt does next: work, say the time was just taken, or say Square doesn't answer. */
export type Scenario = 'ok' | 'taken' | 'down';

export interface MockedAdminBookings {
  bookings: AdminBookingDto[];
  created: AdminBookingRequestDto[];
  moves: { id: string; startAt: string; }[];
  cancels: string[];
  texts: string[];
  searches: string[];
  shares: string[];
  blocks: TimeOffRequestDto[];
  unblocks: string[][];
  scenario: Scenario;
}

/** Made-up customers, two with one name and one with an accent, like the real search has to cope with. */
export const MADE_UP_CUSTOMERS: AdminCustomerDto[] = [
  {
    id: 'C1',
    name: 'Chris Alvarez',
    phone: '+15550100142',
  },
  {
    id: 'C2',
    name: 'Chris Alvarez',
    phone: '+15550100147',
  },
  {
    id: 'C3',
    name: 'Marcus Whitfield',
    phone: '+15550100188',
  },
  {
    id: 'C4',
    name: 'Tomás Brandt',
    phone: '+15550100199',
  },
];

function toMinutes(time: string | null): number {
  const [hours, minutes]: string[] = (time ?? '00:00:00').split(':');
  return Number(hours) * 60 + Number(minutes);
}

/** The shop's calendar day for an instant: en-CA writes YYYY-MM-DD, and date.utils can't be imported here. */
function dayIn(instant: string): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: TEST_SHOP.timeZone }).format(new Date(instant));
}

function fold(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').replace(/\s+/g, ' ').trim().toLowerCase();
}

/** The same rule as the API: 10 digits match the phone, anything else every word of the name. */
function searchCustomers(query: string): AdminCustomerDto[] {
  const digits: string = query.replace(/\D/g, '');
  const isPhone: boolean = !/[a-z]/i.test(query) && digits.length === 10;
  return MADE_UP_CUSTOMERS
    .filter((customer: AdminCustomerDto): boolean => isPhone
      ? customer.phone === `+1${digits}`
      : fold(query).split(' ').every((word: string): boolean => fold(customer.name).includes(word)))
    .slice(0, 10);
}

/** Open times every half hour from 10:00 to 15:30 on the shop's clock (UTC−10), minus what is booked. */
function openDays(
  from: string,
  to: string,
  bookings: AdminBookingDto[],
): AvailableDay[] {
  const today: string = dayIn(new Date(now()).toISOString());
  const taken: Set<number> = new Set<number>(bookings.map((booking: AdminBookingDto): number => Date.parse(booking.startAt)));
  const days: AvailableDay[] = [];
  for (let day: Date = new Date(`${from}T00:00:00Z`); day.toISOString().slice(0, 10) <= to; day = new Date(day.getTime() + DAY_MS)) {
    const date: string = day.toISOString().slice(0, 10);
    if (date < today) {
      continue;
    }
    const times: string[] = [];
    for (let slot: number = 0; slot < 12; slot++) {
      const startAt: number = Date.parse(`${date}T20:00:00Z`) + slot * SLOT_MS;
      if (!taken.has(startAt) && startAt > now() + 2 * 3_600_000) {
        times.push(new Date(startAt).toISOString());
      }
    }
    days.push({
      date,
      times,
    });
  }
  return days;
}

function toBooking(
  id: string,
  startAt: string,
  customer: AdminCustomerDto | null,
  note: string | null = null,
): AdminBookingDto {
  return {
    id,
    startAt,
    endAt: new Date(Date.parse(startAt) + SLOT_MS).toISOString(),
    canChange: true,
    customer,
    isTimeOff: false,
    note,
    isMadeOnThisSite: note !== null,
  };
}

/**
 * How many weeks past this one `daysAhead` days from now falls, on the shop's clock. Weeks run Sunday to
 * Saturday, so on a Saturday "tomorrow" is already next week: a test that seeds a booking then pages forward.
 */
export function weeksAhead(daysAhead: number): number {
  const weekday: number = new Date(`${dayIn(new Date(now()).toISOString())}T00:00:00Z`).getUTCDay();
  return Math.floor((weekday + daysAhead) / 7);
}

/** A booking `daysAhead` days from now at `slot` half hours after 10:00 on the shop's clock. */
export function bookingAt(
  id: string,
  daysAhead: number,
  slot: number,
  customer: AdminCustomerDto | null,
  note: string | null = null,
): AdminBookingDto {
  const day: string = dayIn(new Date(now() + daysAhead * DAY_MS).toISOString());
  return toBooking(
    id,
    new Date(Date.parse(`${day}T20:00:00Z`) + slot * SLOT_MS).toISOString(),
    customer,
    note,
  );
}

/**
 * Stands in for the admin Bookings calls: the calendar's bookings and open times (booked ones leave the open list),
 * customer search, booking, moving and cancelling, and the Google calendar panel. `scenario` makes the next booking
 * or move fail the way the real API would, then goes back to `ok`.
 */
export async function mockAdminBookings(page: Page, seed: AdminBookingDto[]): Promise<MockedAdminBookings> {
  const mocked: MockedAdminBookings = {
    bookings: [...seed],
    created: [],
    moves: [],
    cancels: [],
    texts: [],
    searches: [],
    shares: [],
    blocks: [],
    unblocks: [],
    scenario: 'ok',
  };
  const problem: (route: Route,
    status: number,
    code: string) => Promise<void> = async (
    route: Route,
    status: number,
    code: string,
  ): Promise<void> => {
    await route.fulfill({
      status,
      contentType: 'application/problem+json',
      json: {
        type: 'about:blank',
        title: code,
        status,
        code,
      },
    });
  };
  const failure: (route: Route) => Promise<boolean> = async (route: Route): Promise<boolean> => {
    const scenario: Scenario = mocked.scenario;
    mocked.scenario = 'ok';
    if (scenario === 'taken') {
      await problem(
        route,
        409,
        'slot_unavailable',
      );
    } else if (scenario === 'down') {
      await problem(
        route,
        503,
        'square_unavailable',
      );
    }
    return scenario !== 'ok';
  };

  await page.route(
    (url: URL): boolean => `${url.origin}${url.pathname}` === AVAILABILITY_URL,
    async (route: Route): Promise<void> => {
      const url: URL = new URL(route.request().url());
      await route.fulfill({
        json: openDays(
          url.searchParams.get('from') ?? '',
          url.searchParams.get('to') ?? '',
          mocked.bookings,
        ),
      });
    },
  );
  await page.route(
    (url: URL): boolean => `${url.origin}${url.pathname}` === ADMIN_CUSTOMERS_URL,
    async (route: Route): Promise<void> => {
      const query: string = new URL(route.request().url()).searchParams.get('query') ?? '';
      mocked.searches.push(query);
      await route.fulfill({ json: searchCustomers(query) });
    },
  );
  await page.route(
    (url: URL): boolean => url.href.startsWith(ADMIN_BOOKINGS_URL) && url.pathname.startsWith('/api/admin/bookings'),
    async (route: Route): Promise<void> => {
      const url: URL = new URL(route.request().url());
      const parts: string[] = url.pathname.replace('/api/admin/bookings', '').split('/').filter(Boolean);
      if (route.request().method() === 'GET') {
        const from: string = url.searchParams.get('from') ?? '';
        const to: string = url.searchParams.get('to') ?? '';
        await route.fulfill({
          json: mocked.bookings.filter((booking: AdminBookingDto): boolean => dayIn(booking.startAt) >= from && dayIn(booking.startAt) <= to),
        });
        return;
      }
      if (await failure(route)) {
        return;
      }
      if (parts.length === 0) {
        const request: AdminBookingRequestDto = route.request().postDataJSON() as AdminBookingRequestDto;
        mocked.created.push(request);
        const customer: AdminCustomerDto = request.newCustomer
          ? {
            id: 'NEW',
            name: request.newCustomer.name,
            phone: request.newCustomer.phone,
          }
          : MADE_UP_CUSTOMERS.find((entry: AdminCustomerDto): boolean => entry.id === request.customerId) ?? {
            id: 'C0',
            name: 'Unknown',
            phone: null,
          };
        const booking: AdminBookingDto = toBooking(
          `bk_new-${mocked.created.length}`,
          request.startAt,
          customer,
        );
        mocked.bookings.push(booking);
        await route.fulfill({
          status: 201,
          json: booking,
        });
        return;
      }
      const index: number = mocked.bookings.findIndex((booking: AdminBookingDto): boolean => booking.id === parts[0]);
      if (index < 0) {
        await problem(
          route,
          404,
          'booking_not_found',
        );
      } else if (parts[1] === 'text') {
        mocked.texts.push(parts[0] ?? '');
        await route.fulfill({ status: 204 });
      } else if (parts[1] === 'cancel') {
        mocked.cancels.push(parts[0] ?? '');
        mocked.bookings.splice(index, 1);
        await route.fulfill({ status: 204 });
      } else {
        const startAt: string = (route.request().postDataJSON() as { startAt: string; }).startAt;
        mocked.moves.push({
          id: parts[0] ?? '',
          startAt,
        });
        const moved: AdminBookingDto = toBooking(
          parts[0] ?? '',
          startAt,
          mocked.bookings[index]?.customer ?? null,
        );
        mocked.bookings[index] = moved;
        await route.fulfill({ json: moved });
      }
    },
  );
  await page.route(
    (url: URL): boolean => url.href.startsWith(ADMIN_TIME_OFF_URL),
    async (route: Route): Promise<void> => {
      if (await failure(route)) {
        return;
      }
      if (route.request().url().endsWith('/cancel')) {
        const request: TimeOffCancelRequestDto = route.request().postDataJSON() as TimeOffCancelRequestDto;
        mocked.unblocks.push(request.bookingIds);
        mocked.bookings = mocked.bookings.filter((booking: AdminBookingDto): boolean => !request.bookingIds.includes(booking.id));
        await route.fulfill({ status: 204 });
        return;
      }
      const request: TimeOffRequestDto = route.request().postDataJSON() as TimeOffRequestDto;
      mocked.blocks.push(request);
      const inTheSpan: AdminBookingDto[] = [];
      const toBlock: string[] = [];
      for (let day: Date = new Date(`${request.from}T00:00:00Z`); day.toISOString().slice(0, 10) <= request.to; day = new Date(day.getTime() + DAY_MS)) {
        const date: string = day.toISOString().slice(0, 10);
        for (let slot: number = 0; slot < 12; slot++) {
          const startAt: number = Date.parse(`${date}T20:00:00Z`) + slot * SLOT_MS;
          const minutes: number = 10 * 60 + slot * 30;
          const isTouching: boolean = request.startTime === null
            || (minutes < toMinutes(request.endTime) && toMinutes(request.startTime) < minutes + 30);
          const held: AdminBookingDto | undefined = mocked.bookings.find(
            (booking: AdminBookingDto): boolean => Date.parse(booking.startAt) === startAt,
          );
          if (isTouching && held !== undefined && !held.isTimeOff) {
            inTheSpan.push(held);
          } else if (isTouching && held === undefined && startAt > now() + 2 * 3_600_000) {
            toBlock.push(new Date(startAt).toISOString());
          }
        }
      }
      if (inTheSpan.length > 0) {
        await route.fulfill({
          status: 409,
          contentType: 'application/problem+json',
          json: {
            type: 'about:blank',
            title: 'Bookings are in the way.',
            status: 409,
            code: 'time_off_conflict',
            bookings: inTheSpan,
          },
        });
        return;
      }
      const blocked: AdminBookingDto[] = toBlock.map((startAt: string, index: number): AdminBookingDto => ({
        ...toBooking(
          `bk_off-${mocked.blocks.length}-${index}`,
          startAt,
          null,
        ),
        isTimeOff: true,
      }));
      mocked.bookings.push(...blocked);
      await route.fulfill({
        status: 201,
        json: blocked,
      });
    },
  );
  await page.route(
    (url: URL): boolean => url.href === ADMIN_CALENDAR_URL,
    async (route: Route): Promise<void> => {
      const calendar: AdminCalendarDto = {
        account: 'shop-calendar@example.com',
        calendarName: 'Thad the Barber',
      };
      await route.fulfill({ json: calendar });
    },
  );
  await page.route(
    (url: URL): boolean => url.href === `${ADMIN_CALENDAR_URL}/share`,
    async (route: Route): Promise<void> => {
      mocked.shares.push((route.request().postDataJSON() as { email: string; }).email);
      await route.fulfill({ status: 204 });
    },
  );
  return mocked;
}

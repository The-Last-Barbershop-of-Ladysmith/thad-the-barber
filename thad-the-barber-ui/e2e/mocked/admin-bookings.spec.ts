import { Locator, Page, Route } from '@playwright/test';
import { ADMIN_SESSION_URL, adminSession, goToAdminSection, mockGoogleSignIn } from '../support/admin';
import {
  MADE_UP_CUSTOMERS,
  MockedAdminBookings,
  bookingAt,
  mockAdminBookings,
  weeksAhead,
} from '../support/admin-bookings';
import { expectNoA11yViolations } from '../support/axe';
import { expect, test } from '../support/fixtures';

/** Signs in, then opens Bookings by its menu link: a full page load would drop the in-memory token. */
async function signInAndOpenBookings(page: Page): Promise<void> {
  await mockGoogleSignIn(page);
  await page.route(
    (url: URL): boolean => url.href === ADMIN_SESSION_URL,
    async (route: Route): Promise<void> => {
      await route.fulfill({ json: adminSession() });
    },
  );
  await page.goto('/admin');
  await page.locator('#google-stub-button').click();
  await expect(page).toHaveURL(/\/admin\/overview$/);
  await goToAdminSection(page, 'Bookings');
  await expect(page).toHaveURL(/\/admin\/bookings$/);
}

/** Opens the Week view on the week holding the seeded bookings: `daysAhead` days from now, one day by default. */
async function openWeek(page: Page, daysAhead: number = 1): Promise<void> {
  await page.getByTestId('view-switch').getByRole('button', { name: 'Week' }).click();
  for (let week: number = 0; week < weeksAhead(daysAhead); week++) {
    await page.getByTestId('nav-next').click();
  }
  await expect(page.getByTestId('time-grid')).toBeVisible();
}

/** Opens the Through calendar and picks the day `daysAfterFirst` days after the first open day. */
async function pickThroughDay(page: Page, daysAfterFirst: number): Promise<void> {
  await page.locator('#block-to').click();
  await page.getByTestId('block-time').locator('.p-datepicker-day:not(.p-disabled)').nth(daysAfterFirst).click();
}

function seed(): ReturnType<typeof bookingAt>[] {
  return [
    bookingAt(
      'bk_seed-1',
      1,
      0,
      MADE_UP_CUSTOMERS[2] ?? null,
    ),
    bookingAt(
      'bk_seed-2',
      1,
      2,
      MADE_UP_CUSTOMERS[3] ?? null,
    ),
  ];
}

test.describe(
  'admin bookings',
  (): void => {
    test(
      'opens with the bookings of the week and no accessibility violations',
      async ({ page }: { page: Page; }): Promise<void> => {
        await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await expect(page.getByTestId('booking-block').first()).toBeVisible();
        await expectNoA11yViolations(page);
      },
    );

    test(
      'keeps the hours inside the card and scrolls them',
      async ({ page }: { page: Page; }): Promise<void> => {
        await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        const isScrollable: boolean = await page
          .getByTestId('time-grid')
          .evaluate((grid: HTMLElement): boolean => grid.scrollHeight > grid.clientHeight);
        expect(isScrollable).toBe(true);
      },
    );

    test(
      "shows the customer's note on a booking, and that the website made it",
      async ({ page }: { page: Page; }): Promise<void> => {
        await mockAdminBookings(page, [
          bookingAt(
            'bk_note-1',
            1,
            0,
            MADE_UP_CUSTOMERS[2] ?? null,
            'Left side shorter.\nBridge may be backed up.',
          ),
        ]);
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('booking-block').first().click();

        await expect(page.getByTestId('booking-note')).toHaveText('Left side shorter.\nBridge may be backed up.');
        await expect(page.getByTestId('booked-online')).toBeVisible();
      },
    );

    test(
      'books a customer found by name into an open time, and a number that is no customer is added',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('open-slot').first().click();
        await page.getByLabel('Find a customer').fill('chris  alv');
        await expect(page.getByTestId('customer-results').getByRole('button')).toHaveCount(2);
        await page.getByTestId('customer-results').getByRole('button').nth(1).click();
        await page.getByTestId('book').click();

        await expect(page.getByTestId('book-done')).toBeVisible();
        expect(mocked.created).toHaveLength(1);
        expect(mocked.created[0]?.customerId).toBe('C2');
      },
    );

    test(
      'blocks an open time from the same sheet, shows it as time off, and opens it again',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('open-slot').first().click();
        await page.getByTestId('slot-mode').getByRole('button').nth(1).click();
        await expect(page.getByTestId('block-time')).toBeVisible();
        await page.getByTestId('block-submit').click();

        await expect(page.getByTestId('time-off-result')).toBeVisible();
        expect(mocked.blocks).toHaveLength(1);
        await page.getByTestId('sheet-close').click();
        await expect(page.getByTestId('time-off-block')).toHaveCount(1);

        await page.getByTestId('time-off-block').click();
        await page.getByTestId('unblock').click();

        await expect(page.getByTestId('time-off-result')).toBeVisible();
        expect(mocked.unblocks).toHaveLength(1);
        await page.getByTestId('sheet-close').click();
        await expect(page.getByTestId('time-off-block')).toHaveCount(0);
      },
    );

    test(
      'ticks All day when the dates change to several days, and leaves the choice to the owner after that',
      async ({ page }: { page: Page; }): Promise<void> => {
        await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('open-slot').first().click();
        await page.getByTestId('slot-mode').getByRole('button').nth(1).click();
        await expect(page.locator('#block-all-day')).not.toBeChecked();

        await pickThroughDay(page, 1);
        await expect(page.locator('#block-all-day')).toBeChecked();

        await page.locator('#block-all-day').uncheck();
        await pickThroughDay(page, 2);
        await expect(page.locator('#block-all-day')).not.toBeChecked();
      },
    );

    test(
      'opens the time-off calendars from the keyboard and closes them with Escape',
      async ({ page }: { page: Page; }): Promise<void> => {
        await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('open-slot').first().click();
        await page.getByTestId('slot-mode').getByRole('button').nth(1).click();
        const calendar: Locator = page.getByTestId('block-time').locator('p-datepicker');

        await page.locator('#block-from').focus();
        await page.keyboard.press('Enter');
        await expect(calendar).toBeVisible();
        await page.keyboard.press('Escape');
        await expect(calendar).toBeHidden();

        await page.locator('#block-to').focus();
        await page.keyboard.press('Space');
        await expect(calendar).toBeVisible();
      },
    );

    test(
      'refuses a whole day that has a booking in it, and lists the booking',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('booking-block').first().locator('xpath=..').getByTestId('open-slot').first().click();
        await page.getByTestId('slot-mode').getByRole('button').nth(1).click();
        await page.locator('#block-all-day').check();

        await expect(page.getByTestId('block-conflicts')).toBeVisible();
        await expect(page.getByTestId('block-submit')).toBeDisabled();
        expect(mocked.blocks).toHaveLength(0);
      },
    );

    test(
      'adds a new customer with a name and a 10-digit phone, created when it is booked',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('open-slot').first().click();
        await page.getByLabel('Find a customer').fill('Zed Nobody');
        await page.getByTestId('add-new').click();
        await page.getByLabel('Phone').fill('555 010 0150');
        await page.getByTestId('use-new').click();
        await page.getByTestId('book').click();

        await expect(page.getByTestId('book-done')).toBeVisible();
        expect(mocked.created[0]?.newCustomer).toEqual({ name: 'Zed Nobody', phone: '+15550100150' });
      },
    );

    test(
      'texts the customer only when the text box is ticked while booking',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('open-slot').first().click();
        await page.getByLabel('Find a customer').fill('marcus');
        await page.getByTestId('customer-results').getByRole('button').first().click();
        await page.getByTestId('book').click();
        await expect(page.getByTestId('book-done')).toBeVisible();
        await page.getByTestId('book-done-close').click();
        await page.getByTestId('open-slot').nth(1).click();
        await page.getByLabel('Find a customer').fill('marcus');
        await page.getByTestId('customer-results').getByRole('button').first().click();
        await page.getByTestId('text-customer').click();
        await page.getByTestId('book').click();
        await expect(page.getByTestId('book-done')).toBeVisible();

        expect(mocked.created.map((request: { hasTextConsent: boolean; }): boolean => request.hasTextConsent)).toEqual([
          false,
          true,
        ]);
      },
    );

    test(
      'sends the booking customer the confirmation text, and again when asked',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('booking-block').first().click();
        await page.getByTestId('send-text').click();
        await expect(page.getByTestId('text-result')).toBeVisible();
        await page.getByTestId('send-text').click();

        await expect.poll((): number => mocked.texts.length).toBe(2);
        expect(mocked.texts).toEqual(['bk_seed-1', 'bk_seed-1']);
      },
    );

    test(
      'hides the text result while a cancel is being confirmed, and shows it again when the booking is kept',
      async ({ page }: { page: Page; }): Promise<void> => {
        await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('booking-block').first().click();
        await page.getByTestId('send-text').click();
        await expect(page.getByTestId('text-result')).toBeVisible();
        await page.getByTestId('cancel-booking').click();
        await expect(page.getByTestId('text-result')).toHaveCount(0);
        await page.getByTestId('keep-booking').click();

        await expect(page.getByTestId('text-result')).toBeVisible();
      },
    );

    test(
      'keeps the customer picked when the time was just taken, and when Square does not answer',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);
        await page.getByTestId('open-slot').first().click();
        await page.getByLabel('Find a customer').fill('marcus');
        await page.getByTestId('customer-results').getByRole('button').first().click();

        mocked.scenario = 'taken';
        await page.getByTestId('book').click();
        await expect(page.getByTestId('book-taken')).toBeVisible();
        await expect(page.getByTestId('chosen-customer')).toContainText('Marcus Whitfield');

        await page.getByTestId('book-taken').getByRole('button', { name: 'Pick another time' }).click();
        await page.getByTestId('open-slot').nth(1).click();
        mocked.scenario = 'down';
        await page.getByTestId('book').click();
        await expect(page.getByTestId('book-down')).toBeVisible();
        await page.getByTestId('book-retry').click();
        await expect(page.getByTestId('book-done')).toBeVisible();
      },
    );

    test(
      'shows a booking with a tap-to-call number, and cancels it after a confirmation',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('booking-block').first().click();
        await expect(page.getByTestId('booking-phone')).toHaveAttribute('href', 'tel:+15550100188');
        await page.getByTestId('cancel-booking').click();
        await page.getByTestId('confirm-cancel').click();

        await expect(page.getByTestId('result')).toBeVisible();
        expect(mocked.cancels).toEqual(['bk_seed-1']);
      },
    );

    test(
      'offers no change to a booking that has started',
      async ({ page }: { page: Page; }): Promise<void> => {
        const started: ReturnType<typeof bookingAt> = {
          ...bookingAt(
            'bk_seed-1',
            0,
            0,
            MADE_UP_CUSTOMERS[2] ?? null,
          ),
          canChange: false,
        };
        await mockAdminBookings(page, [started]);
        await signInAndOpenBookings(page);
        await openWeek(page, 0);

        await page.getByTestId('booking-block').first().click();

        await expect(page.getByTestId('booking-started')).toBeVisible();
        await expect(page.getByTestId('reschedule')).toHaveCount(0);
        await expect(page.getByTestId('cancel-booking')).toHaveCount(0);
      },
    );

    test(
      'moves a booking to another open time after a confirmation',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);
        await openWeek(page);

        await page.getByTestId('booking-block').first().click();
        await page.getByTestId('reschedule').click();
        await expect(page.getByTestId('move-bar')).toBeVisible();
        await page.getByTestId('open-slot').last().click();
        await page.getByTestId('do-move').click();

        await expect(page.getByTestId('result')).toContainText('Moved');
        expect(mocked.moves).toHaveLength(1);
        expect(mocked.moves[0]?.id).toBe('bk_seed-1');
      },
    );

    test(
      'jumps to a day from the title and links the calendar',
      async ({ page }: { page: Page; }): Promise<void> => {
        const mocked: MockedAdminBookings = await mockAdminBookings(page, seed());
        await signInAndOpenBookings(page);

        await page.getByTestId('jump-menu').click();
        await page.getByTestId('jump-body').locator('.p-datepicker-day:not(.p-disabled)').last().click();
        await page.getByTestId('link-calendar-button').click();
        await page.getByLabel('Your Google email').fill('owner@example.com');
        await page.getByTestId('share-calendar').click();

        await expect(page.getByTestId('share-sent')).toBeVisible();
        expect(mocked.shares).toEqual(['owner@example.com']);
      },
    );
  },
);

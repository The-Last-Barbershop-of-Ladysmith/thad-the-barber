import { Page, Route } from '@playwright/test';
import { TEST_SHOP } from '../../src/testing/test-shop';
import { Weekday } from '../../src/app/shared/models/weekday.model';
import { expect, test } from '../support/fixtures';
import { SHOP_URL } from '../support/shop';

const SPLIT_SHIFT_SHOP = {
  ...TEST_SHOP,
  hours: [
    { day: Weekday.Tuesday, opens: '10:00:00', closes: '19:00:00' },
    { day: Weekday.Wednesday, opens: '10:00:00', closes: '13:00:00' },
    { day: Weekday.Wednesday, opens: '16:00:00', closes: '19:00:00' },
    { day: Weekday.Thursday, opens: '10:00:00', closes: '19:00:00' },
    { day: Weekday.Saturday, opens: '10:00:00', closes: '19:00:00' },
    { day: Weekday.Sunday, opens: '10:00:00', closes: '16:00:00' },
  ],
};

test.describe(
  'hours list',
  (): void => {
    for (const width of [320, 360, 390, 412, 768]) {
      test(
        `${width}px: a day's name stays on one line when its hours are a split shift`,
        async ({ page }: { page: Page; }): Promise<void> => {
          await page.route(SHOP_URL, (route: Route): Promise<void> => route.fulfill({ json: SPLIT_SHIFT_SHOP }));
          await page.setViewportSize({ width, height: 900 });
          await page.goto('/');
          const rows = page.locator('.table-row .day-name');
          await expect(rows.first()).toBeVisible();

          const brokenNames: string[] = await rows.evaluateAll((names: Element[]): string[] =>
            names
              .filter((name: Element): boolean => name.getClientRects().length > 1)
              .map((name: Element): string => name.textContent ?? ''));

          expect(brokenNames).toEqual([]);
          const overflow: number = await page.evaluate((): number => document.documentElement.scrollWidth - window.innerWidth);
          expect(overflow).toBeLessThanOrEqual(0);
        },
      );
    }
  },
);

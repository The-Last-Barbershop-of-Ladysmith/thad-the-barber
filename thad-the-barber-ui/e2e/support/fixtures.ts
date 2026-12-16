import { Page, Route, test as base, expect } from '@playwright/test';
import {
  fulfillAvailability,
  fulfillManagedBooking,
  fulfillNextTimes,
  isAvailabilityRequest,
  isManagedBookingRequest,
  isNextTimesRequest,
} from './booking';
import { fulfillAdminOverview, isAdminOverviewRequest } from './admin';
import { fulfillStaticMap, isStaticMap } from './map';
import { fulfillAnnouncements, isAnnouncementsRequest } from './announcements';
import { fulfillGallery, isGalleryRequest } from './gallery';
import { fulfillMedia, isMedia } from './media';
import { fulfillReviews, isReviewsRequest } from './reviews';
import { fulfillRecaptcha, fulfillSession, isRecaptchaScript, isSessionRequest } from './session';
import { fulfillShop, isShopRequest } from './shop';

interface CspReporter { reportCspViolation: (violation: string) => void; }

export function isTelemetryIngestion(url: URL): boolean {
  return url.pathname === '/v2/track';
}

/**
 * The mocked suite's `page`: any `/api/*` call a test hasn't routed fails the test, and so does any CSP violation.
 * Telemetry is accepted and dropped, so test runs never reach App Insights, and the media container serves images.
 * Google's reCAPTCHA script is a stub and `/api/session` issues a made-up token (`session.ts`),
 * since every API call needs a session token. `GET /api/shop` returns the made-up shop in
 * `src/testing/test-shop.ts` (`shop.ts`), availability opens every day from today, the next open times are six over
 * the next three days, and any booking asked for by ID is upcoming (`booking.ts`).
 * The admin overview's three lists answer empty until a test mocks them (`admin.ts`).
 * Tests mock endpoints with their own `page.route`, which takes precedence over the catch-all.
 * Each test already gets a fresh browser context, so localStorage starts empty.
 * No fake clock: `page.clock` stalls PrimeNG's drawer animation.
 */
export const test: typeof base = base.extend({
  page: async ({ page }: { page: Page; }, use: (page: Page) => Promise<void>): Promise<void> => {
    const unmocked: string[] = [];
    await page.route(
      (url: URL): boolean => url.pathname.startsWith('/api/'),
      async (route: Route): Promise<void> => {
        unmocked.push(`${route.request().method()} ${route.request().url()}`);
        await route.fulfill({ status: 501 });
      },
    );

    await page.route(isAdminOverviewRequest, fulfillAdminOverview);
    await page.route(isTelemetryIngestion, (route: Route): Promise<void> => route.fulfill({ status: 200, json: {} }));
    await page.route(isMedia, fulfillMedia);
    await page.route(isGalleryRequest, fulfillGallery);
    await page.route(isAnnouncementsRequest, fulfillAnnouncements);
    await page.route(isStaticMap, fulfillStaticMap);
    await page.route(isRecaptchaScript, fulfillRecaptcha);
    await page.route(isSessionRequest, fulfillSession);
    await page.route(isShopRequest, fulfillShop);
    await page.route(isReviewsRequest, fulfillReviews);
    await page.route(isAvailabilityRequest, fulfillAvailability);
    await page.route(isNextTimesRequest, fulfillNextTimes);
    await page.route(isManagedBookingRequest, fulfillManagedBooking);

    const cspViolations: string[] = [];
    await page.exposeFunction('reportCspViolation', (violation: string): void => {
      cspViolations.push(violation);
    });
    await page.addInitScript((): void => {
      document.addEventListener('securitypolicyviolation', (event: SecurityPolicyViolationEvent): void => {
        // The sample (the first 80 characters of an inline style or script) and the source name what was blocked, so a
        // flaky violation in CI can be traced to the code that injected it.
        (window as unknown as CspReporter).reportCspViolation(
          `${event.effectiveDirective} blocked ${event.blockedURI || 'inline'} on ${location.pathname} ` +
          `(${event.sourceFile || 'no source'}:${event.lineNumber}) sample: ${event.sample}`,
        );
      });
    });

    await use(page);

    expect(unmocked, 'API calls without a mock').toEqual([]);
    expect(cspViolations, 'CSP violations').toEqual([]);
  },
});

export { expect };

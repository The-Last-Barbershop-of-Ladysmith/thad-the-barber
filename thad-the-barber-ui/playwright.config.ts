import { PlaywrightTestConfig, Project, defineConfig } from '@playwright/test';
import { TEST_SHOP } from './src/testing/test-shop';
import { environment } from './src/environments/environment.development';

const isCi: boolean = !!process.env['CI'];
const isGithubActions: boolean = !!process.env['GITHUB_ACTIONS'];
const baseURL: string = environment.siteUrl;

const desktop: Project['use'] = { viewport: { width: 1280, height: 800 } };

const mobile: Project['use'] = {
  viewport: { width: 390, height: 844 },
  isMobile: true,
  hasTouch: true,
  deviceScaleFactor: 3,
};

/**
 * These two set their own width and only measure CSS geometry, so the mobile projects would repeat the desktop ones.
 * (layout-reflow and layout-shift stay on every project: mobile emulation lays out narrow pages differently.)
 */
const desktopOnly: RegExp = /(book-layout|home-layout)\.spec\.ts$/;

/** Mocked-API suite: runs against `ng serve`; the deployed-site smoke suite has its own config. */
const config: PlaywrightTestConfig = defineConfig({
  testDir: './e2e/mocked',
  fullyParallel: true,
  forbidOnly: isCi,
  retries: isCi ? 2 : 0,
  // The unminified dev server slows down when every worker is busy; a booking run with two axe scans
  // can pass 30 s on WebKit, and a lazy route can take over 5 s.
  timeout: 60_000,
  expect: { timeout: 10_000 },
  // GitHub Actions shards the suite; each shard writes a blob that the e2e job merges into the HTML and JSON reports.
  reporter: isGithubActions
    ? [['github'], ['blob']]
    : [
      ['list'],
      ['html', { open: 'never' }],
      // Read by `npm run e2e:summary` for the PR comment; CI gets it from `npm run e2e:merge`.
      ['json', { outputFile: 'test-results/results.json' }],
    ],
  use: {
    baseURL,
    // The browser runs on the test shop's clock, so "today" is the same day for the page and for the mocked
    // availability; in UTC the two differ for ten hours a day and the calendar can have no day to tab to.
    timezoneId: TEST_SHOP.timeZone,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'retain-on-failure',
  },
  projects: [
    { name: 'chromium-desktop', use: { browserName: 'chromium', ...desktop } },
    {
      name: 'chromium-mobile',
      use: { browserName: 'chromium', ...mobile },
      testIgnore: desktopOnly,
    },
    { name: 'webkit-desktop', use: { browserName: 'webkit', ...desktop } },
    {
      name: 'webkit-mobile',
      use: { browserName: 'webkit', ...mobile },
      testIgnore: desktopOnly,
    },
  ],
  webServer: {
    // CI tests what deploys: the optimized build served by Express, with its CSP header and real 404s. The ui job
    // builds it (locally, run `npm run build:express:test` first).
    command: isCi ? 'npm --prefix ../thad-the-barber-express start' : 'npm start',
    env: { PORT: new URL(baseURL).port, ERROR_TEST_ROUTE: 'true' },
    url: baseURL,
    reuseExistingServer: !isCi,
    timeout: 180_000,
  },
});

export default config;

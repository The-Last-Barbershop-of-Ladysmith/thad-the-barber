# Thad The Barber UI

Angular 22 site for Thad The Barber: a one-page home with announcements, hours, location, reviews and gallery, plus a booking page. Built from the wireframe in `../wireframe/site`. See [docs/wireframe-audit.md](docs/wireframe-audit.md) for how each wireframe element maps into the app.

## Stack

| Package | Version | Purpose |
| --- | --- | --- |
| Angular | 22.2 | Framework (standalone, zoneless, signals) |
| PrimeNG | 22.1 | UI components, styled mode |
| @primeuix/themes | 3.0 | Aura preset, extended in `src/app/theme` |
| NgRx Store / Effects / DevTools | 22.0 | State management |
| Tailwind CSS | 4.3 | Utilities and responsive layout (no PrimeFlex) |
| tailwindcss-primeui | 0.6 | Tailwind utilities mapped to PrimeNG tokens |
| PrimeIcons | 8.0 | Icons |
| TypeScript | 6.0 | |
| Vitest | 5.0 | Unit tests (`ng test`) |
| Playwright | 1.63 | End-to-end and smoke tests (`e2e/`) |
| @axe-core/playwright | 4.13 | Accessibility checks in the end-to-end tests |

## Requirements

- **Node ^22.22.3, ^24.15.0 or >=26.** The Angular 22 CLI refuses to run on older versions.
- **PrimeUI license key.** PrimeNG 22 shows an "Invalid PrimeUI License" banner until you add a key. The free [Community License](https://primeui.dev/licenses/community) covers a business this size. Put the key in `PRIMEUI_LICENSE` in `src/app/core/config/primeui-license.ts` (one key for dev, test and prod). The key is built to ship in the bundle and contains nothing secret.

## Commands

```bash
npm install
npm start          # dev server at http://localhost:4200
npm run build      # production build to dist/
npx ng build -c devCloud   # Azure dev build (also -c test)
npm run build:express:dev  # build into ../thad-the-barber-express/public/app/thad-the-barber-ui (also :dev-cloud, :test, :production)
npm run start:express:dev  # that build, served by Express at http://localhost:3000
npm test           # unit tests (Vitest)
npx playwright install chromium webkit   # once, for the end-to-end tests
npm run e2e:chromium  # the same, Chromium only: what every PR runs; e2e:webkit runs the WebKit half
npm run e2e        # end-to-end tests against mocks (starts ng serve unless it's already running; CI=1 uses Express and needs `npm run build:express:test` first)
npm run e2e:smoke  # smoke tests against the local site and API; set BASE_URL and API_BASE_URL for a deployed site
```

### End-to-end tests

- `e2e/mocked/*.spec.ts` run on Chromium and WebKit, each at desktop (1280×800) and mobile (390×844); pull requests run the Chromium half, (`book-layout` and `home-layout` run on the desktop projects only) and `e2e-webkit.yml` runs the WebKit half nightly, on `release/**` and `hotfix/**` pushes and on demand, against `ng serve` locally and, with `CI` set, against the `test` build served by Express on port 4200. Only Express sends the CSP header and real 404s, so the 404-status test runs in CI only. Each test gets a fresh browser context, so localStorage starts empty.
- Import `test` and `expect` from `e2e/support/fixtures.ts`, not `@playwright/test`. Its `page` fails the test on any `/api/*` call the test hasn't mocked with `page.route`, and on any CSP violation.
- `expectNoA11yViolations(page)` in `e2e/support/axe.ts` runs axe with the WCAG 2.0–2.2 A/AA tags plus `region`, contrast included. `incomplete` results are attached to the report for a manual check. Violations already tracked in M4 are listed in `e2e/support/known-a11y-issues.ts` with their issue number; they're attached instead of failing. Remove an entry when its issue is fixed. Until the M4 audit, `FAIL_ON_VIOLATIONS` in `axe.ts` is off, so every violation is attached to the report and none fails a test; turn it back on after the audit.
- `e2e/smoke/` has its own config (`playwright.smoke.config.ts`). `BASE_URL` is the web app and `API_BASE_URL` the API, including `/api`, because the web app doesn't proxy the API. Unset, they default to `siteUrl` and `apiBaseUrl` from `environment.development.ts`, so the suite also runs from the Testing explorer (tick `playwright.smoke.config.ts` in the Playwright section). Each check retries for up to 3 minutes to ride out F1 cold starts.
- Traces, screenshots and video are kept for failed tests in `test-results/`. `npx playwright show-report` opens the HTML report.

### CI

`.github/workflows/ci.yml` runs five checks on every PR into `dev/**`, `release/**`, `hotfix/**` and `main`: `ui` (lint, unit tests, and the `test` build, the optimized build with test URLs), `express` (the Express app's audit and tests), `api` (build, tests, at least 80% line coverage), `e2e` (the mocked suite on Chromium against the `ui` check's build served by Express; WebKit runs in `e2e-webkit.yml`) and `lighthouse` (the same build). `e2e` and `lighthouse` wait for `ui` and download its build instead of building again. Every run uploads the Playwright report (with traces, screenshots and video for failed tests), the Lighthouse reports and the API coverage report as zip artifacts. On PRs from this repo, the `report` job also publishes them to the Entra-protected reports viewer and links them from the PR comment and job summaries ([CI reports](../docs/environments.md#ci-reports)).

Each run writes a job summary (API coverage, Playwright totals with any failed or flaky tests, the Lighthouse score table), and a `report` job posts the same summary as one PR comment, which later runs update. `npm run e2e:summary` (`ci/e2e-summary.ts`) builds the Playwright part from the JSON report CI writes to `test-results/results.json`.

The `lighthouse` check runs Lighthouse (mobile) on `/`, `/book`, `/privacy`, `/accessibility` and `/contact`, then `npm run lighthouse:check` (`ci/lighthouse-check.ts`) fails it when accessibility is under 95, or best practices or SEO under 90. Performance must reach 80 on `/` and 75 on `/book`, as the median of five runs (the full run plus four in `lighthouse-results/runs/`, read by `ci/lighthouse-runs.ts`), the median layout shift on those two pages must stay at or under 0.1, and every page reports it (the other pages report performance only; noindex pages such as `/book/manage` are left out because they cannot pass SEO). The floors sit about 10 points under what CI last measured, since runner noise is large; #287 raises them as the startup JavaScript shrinks, and #91 sets the real budgets. CI serves the `test` build with Express and `NOINDEX=false`, since the noindex header dev and test send would fail SEO. To run it locally, serve the site the same way (`npm run build:express:test`, then `NOINDEX=false PORT=4200 npm --prefix ../thad-the-barber-express start`), write `lighthouse-results/<name>.report.json` with `npx lighthouse <url> --output=json --output-path=lighthouse-results/<name>`, then run the check (add `runs/<name>-<n>.report.json` files to use the median).

### Environments

Each build configuration swaps `src/environments/environment.ts` for its own file (`fileReplacements` in `angular.json`). Every file is typed by `environment.model.ts`, so a missing field fails any build. Everything in them ships in the public bundle, so never put a secret there.

| Configuration | File | Used for |
| --- | --- | --- |
| `development` (`ng serve` default) | `environment.development.ts` | Local; calls the API from `dotnet run` at `http://localhost:5078/api` |
| `devCloud` | `environment.dev-cloud.ts` | Azure dev (`as-ttb-ui-dev-eastus`) |
| `test` | `environment.test.ts` | Azure test (`as-ttb-ui-test-eastus`) |
| `production` (`ng build` default) | `environment.ts` | Prod |

Fields: `production`, `apiBaseUrl` (absolute, includes `/api`), `siteUrl`, `mediaBaseUrl` (only the CSP `img-src` reads it; the gallery and announcement image URLs come from the API), `recaptchaSiteKey`, `appInsightsConnectionString` and `googleTagManagerId` (prod only; empty elsewhere. `provideTagManager` in `core/telemetry/` loads the GTM container after the first render, never on `/admin`, and `write-express-files.ts` adds Google's analytics origins to the CSP only when it is set). Build request URLs as `${environment.apiBaseUrl}/path`. Unit tests run with the `development` replacement, and Vitest only picks up `*.spec.ts` files, because `environment.test.ts` would otherwise match its `*.test.ts` pattern.

**Browser telemetry** (`core/telemetry/`, #121): `app.config.browser.ts` adds `provideTelemetry(environment)`, so prerendering never loads the SDK. With an empty `appInsightsConnectionString` it does nothing. Otherwise it loads the App Insights SDK (`@microsoft/applicationinsights-web`) in its own lazy chunk after the first render (about a fifth of the startup JavaScript), so errors thrown before it arrives are toasted and logged but not sent. `ErrorToastService` stays the one `ErrorHandler`; once the SDK is up it registers a reporter that sends each uncaught error as an exception. It tracks the landing page, then a page view on each `NavigationEnd`, and sends `traceparent` to the API host only. No cookies, no CDN config fetch, and query strings and fragments are stripped from telemetry URLs (BR-23). The mocked e2e fixture answers the ingestion endpoint itself, so test runs never reach App Insights.

**API session** (#66): every `/api/*` call but `/session` carries `Authorization: Bearer` from `core/interceptors/session.interceptor.ts`; on a 401 it gets one new token and retries once. `SessionService` (`core/services/`) gets the token from `POST /api/session` with a reCAPTCHA token (`RecaptchaService` loads Google's `enterprise.js` on first use, because the keys are reCAPTCHA Enterprise score keys), keeps it in memory only, shares one fetch between concurrent callers, and fetches a new one once the last is within a minute of expiry. That happens on demand, not on a timer, so an idle tab spends no assessments. Nothing asks for a token until an API call needs one; the first call fetches it. A failed bot check (reCAPTCHA can't load or doesn't answer within 10 s, or 403 `bot_check_failed`) shows the call/text message and turns off Confirm (BR-24); a later failure of another kind doesn't clear it. The badge is hidden in `styles.css` only while Google's notice, under the Confirm button, is on the page. The mocked e2e fixture stubs Google's script and answers `/api/session` (`e2e/support/session.ts`).

## Folder structure

```
src/
├── index.html                      # <html class="app-dark"> turns on the dark scheme
├── styles.css                      # CSS layer order + Tailwind + tailwindcss-primeui + theme bridge
├── environments/                   # one file per build configuration (see Environments)
└── app/
    ├── app.ts / app.config.ts (+ .browser / .server) / app.routes.ts
    ├── theme/                      # All design tokens
    │   ├── tokens/primitive.ts     #   raw palette (copper, espresso, ink), radii, font
    │   ├── tokens/semantic.ts      #   primary, surface, text, content, formField, overlay + brand `extend`
    │   ├── tokens/components/      #   one file per PrimeNG component override
    │   ├── thad-preset.ts          #   definePreset(Aura, …) + theme options (cssLayer, dark selector)
    │   └── tailwind/theme.css      #   Tailwind @theme mapping + named utilities (eyebrow, photo-frame…)
    ├── core/
    │   ├── config/shop-info.ts     # site content + fallback name/phone/booking URL, home sections
    │   ├── config/primeui-license.ts  # PrimeNG license key (all environments)
    │   ├── interceptors/session.interceptor.ts   # Bearer token on API calls, one retry on a 401
    │   ├── models/                 # shop/ holds one file per shop model
    │   ├── services/shop.service.ts         # GET /api/shop (anonymous)
    │   ├── services/shop-hours.service.ts   # hours table + live "Open now" status, on the shop's clock
    │   ├── services/session.service.ts + recaptcha.service.ts   # in-memory session JWT from POST /api/session
    │   └── telemetry/              # provideTelemetry (App Insights in the browser) + URL-stripping initializer
    ├── shared/
    │   ├── components/             # backdrop, section-heading, hours-list
    │   └── utils/date.utils.ts
    ├── layout/                     # header (desktop nav + mobile drawer), footer
    ├── store/                      # root store: app.state, app.actions, app.feature, app.effects
    └── features/
        ├── home/
        │   ├── home.ts / home.html / home.routes.ts
        │   ├── components/         # hero, sms-signup, hours, announcements, visit (gallery and testimonials are `features/gallery/` and `features/reviews/`)
        │   ├── data/  models/  services/
        │   └── state/              # home.state, home.actions, home.feature, home.effects
        └── booking/
            ├── booking.ts / booking.html / booking.routes.ts
            ├── components/         # date-step, time-step, details-step, booking-summary
            ├── models/  services/  # availability.service, booking.service
            └── state/              # booking.state, booking.actions, booking.feature, booking.effects
```

File names follow the Angular 22 CLI style (`home.ts` / class `Home`, no `.component` suffix).

## State

Each state folder has four files:

- `*.state.ts`: the state interface and initial state
- `*.actions.ts`: an `<Slice>ActionTypes` enum of `[Source]`-prefixed type strings and one `createAction` per action (`ShopInfoRequest`, `ShopInfoRequestSuccess`, `ShopInfoRequestFailure`), wrapped one argument per line, with inline `props<{ … }>()` payloads
- `*.feature.ts`: `createFeature` with the reducer. It generates a feature selector scoped to the slice key (for example `selectBookingState`), a selector for every property, and `extraSelectors` for derived values.
- `*.effects.ts`: functional effects that call the feature's services

The `layout`, `shop` and `announcements` slices are root reducers in `app.config.ts`, because the header and footer read them on every page or a partly saved slice needs its initial state in place; `home`, `gallery` and `reviews` register on the home route and `booking` on the booking routes. The root slices' effects (`shop`, `announcements`) register there too; a feature's own effects register in `<feature>.routes.ts` with `provideEffects`.

## Theming

Styling follows one rule: **if PrimeNG has a component for it, restyle it with tokens instead of building a new component.**

| Wireframe element | PrimeNG component | Token file |
| --- | --- | --- |
| Gradient CTA ("Book a cut") | `pButton` (primary) | `button.ts` |
| Outlined copper button (phone, "Book a kids cut") | `pButton [outlined]` | `button.ts` |
| Glass circle arrows, menu, social icons | `pButton severity="secondary" [rounded]` | `button.ts` |
| "Get directions →" | `pButton [link]` | `button.ts` |
| Frosted section panels, booking summary | `p-card` | `card.ts` |
| Announcements slider + dots | `p-carousel` (composable API) | `carousel.ts` |
| Gallery lightbox | `p-galleria` full-screen | `galleria.ts` |
| Booking date list | `p-selectbutton` (`date-list`), month picker in `p-popover` | `selectbutton.ts` |
| Time slots | `p-selectbutton` / toggle buttons | `selectbutton.ts` |
| Phone inputs | `p-inputmask` (form field tokens) | `semantic.ts` → `formField` |
| "You're on the list" / "You're booked", field errors, inline warnings | `p-message` (`info`, `success`, `warn`, `error`) | `message.ts` |
| Short results not tied to one spot ("Link copied") | `p-toast` | `toast.ts` |
| Review stars | `p-rating` readonly | `rating.ts` |
| Mobile menu | `p-drawer` | `drawer.ts` |

Brand values PrimeNG has no slot for (glass background, CTA glow, dividers, the success/warn/error colors) live under `semantic.extend.brand` and become `--p-brand-*` CSS variables. `tailwind/theme.css` exposes them as Tailwind colors and utilities:

- Colors: `text-primary`, `bg-surface-950`, `text-muted-color`, `border-surface` (from tailwindcss-primeui), plus `text-mint`, `border-divider`, `bg-ink`
- Radii: `rounded-control`, `rounded-tile`, `rounded-panel`
- Type: `eyebrow`, `display-title`, `section-title`, `lead`, `body-copy`, `small-print`, `field-label`, `rich-text` (Syne for headings, Plus Jakarta Sans for the rest, self-hosted from `@fontsource-variable`)
- Links: `nav-link` (menus and lists), `inline-link` (inside running text), `external-link` (adds the `pi-external-link` icon to a link that opens a new tab; its markup still adds a `sr-only` "(opens in a new tab)")
- Surfaces: `photo-frame`, `photo-mat`, `media-placeholder`

The layer order in `styles.css` (`theme, base, primeng, components, utilities`) lets Tailwind utilities override PrimeNG styles without `!important`.

**Outside Angular** (#68): `theme/brand-css.ts` asks PrimeNG's own generator for the primitive and semantic CSS variables (`--p-copper-500`, `--p-focus-ring-color`, `--p-brand-*`, …), so they always match the theme. The `build:express:*` post-build hook (`scripts/write-express-files.ts`, which bundles it with esbuild) writes them to `brand.css` next to the build, where Express serves them at `/brand.css` for its error pages, and copies the two fonts' `@font-face` rules from the built stylesheet to `fonts.css` beside it. It also lists the Latin font files and PrimeIcons' woff2 in `font-preloads.json`, which Express preloads on each page in place of Angular's unused `.eot` preload (#243). Put `class="app-dark"` on `<html>` as the app does. A Playwright test in CI checks that every variable in `brand.css` computes to the same value as on the live page.

## Feedback messages

Success, warning and error messages look and behave the same everywhere (#110):

| Use | When | Examples |
| --- | --- | --- |
| Inline `p-message` | The message belongs to a place on the page, or the customer has to act on it | Field errors, "booking is down, call or text", slot just taken, offline banner, expired manage link |
| `p-toast` | A short result that isn't tied to one spot on the page | Link copied, cancel/reschedule succeeded, admin "Saved", the global error handler's message |

- A toast is never the only place important information appears; a success toast repeats a state the page already shows.
- The app shell (`app.html`) holds the only `<p-toast>`: bottom-right (full width along the bottom under 40rem), with `preventOpenDuplicates`. `MessageService` is provided once in `app.config.ts`; inject it directly, never provide it in a component (that creates a second instance the shell toast never sees), and don't wrap it.
- `success` and `info` toasts close after 4 s. `warn` and `error` pass `sticky: true` to `MessageService.add(...)`, so they stay until closed (WCAG 2.2.1).
- Wording is written where the message is raised, never raw error text or an HTTP status.
- `p-message` takes a severity and its icon, so color is never the only cue: success `pi pi-check`, info `pi pi-info-circle`, warn `pi pi-exclamation-triangle`, error `pi pi-times-circle`. Field errors use `variant="simple" size="small"`. Errors the customer must fix aren't closable.
- Colors: `info` is copper (the app has no blue state); `success`, `warn` and `error` come from `brand.success`, `brand.warn` and `brand.error` in `semantic.ts`. `tokens/components/severity.ts` holds what `message.ts` and `toast.ts` share per severity, so the two always match. Toasts are opaque so their text keeps its contrast over the backdrop.
- Announcements that fail to load hide silently, with no message. The gallery and reviews show a placeholder while loading and a short note when empty or failed.

## Component conventions

- **Templates** go in a `.html` file. Only templates of 4 lines or fewer stay inline.
- **Wrap, don't style the host.** Each template has its own root element (such as `<section class="page-section">`). Avoid `host: { class }` and `:host` rules.
- **Class lists:** an element can carry at most 2 plain Tailwind utilities. Anything longer moves to a named class in the component's `.scss`. These don't count toward the limit and stay inline:
  - Theme utilities: `stack`, `page-section`, `eyebrow`, `photo-frame`, and so on
  - Breakpoint utilities: `md:`, `lg:` and similar
- **SCSS nests** to follow the template's DOM tree. Content that PrimeNG renders into an overlay (drawer links, Galleria lightbox) stays top-level, because it isn't inside the component's markup at runtime.
- **SCSS never sets a property that an inline breakpoint class changes.** Component styles are unlayered, so they beat every Tailwind utility. For a responsive property, keep the base value inline too, for example `px-6 md:px-8`.
- **Link colors:** set `--link-color` for `nav-link` and `inline-link`, not `color`, so the copper hover still applies.

## TypeScript conventions and linting

Lint config lives in `eslint.config.js`; `npm run lint` checks and `npm run lint:fix` fixes formatting.

- **Base rule sets:**
  - ESLint recommended
  - typescript-eslint `strictTypeChecked` + `stylisticTypeChecked`
  - angular-eslint recommended, including template accessibility
- **Explicit types everywhere.** Every variable, class property, parameter (including callback and destructured parameters) and return value is annotated.
  - `@typescript-eslint/typedef` enforces the variable and parameter annotations. typescript-eslint marks this rule deprecated because its guidance is to let TypeScript infer local variables. It still works in v8; replace it if a future major version removes it.
  - **One exception:** NgRx doesn't export the types returned by `createAction` and `createFeature`, so those declarations carry a one-line `eslint-disable` with that reason.
- **Semicolons** end every statement and every interface/type member.
- **One item per line from 3 items** for array items, object properties, type members, call arguments, function parameters and destructured properties. 1–2 items may stay on one line or be wrapped, with brackets that match. RxJS `pipe(...)` puts each operator on its own line from 2 operators. `@stylistic` has no item threshold for properties, arguments, parameters or destructuring, so `eslint/items-per-line.js` covers those.
- **Imports stay on one line** and wrap, one name per line, only past 120 characters, as Prettier does, so import sections stay short. `eslint-plugin-import-newlines` enforces it (`forceSingleLine: true`, no item limit), and `npm run lint:fix` joins imports that fit.
- **Stricter compiler:** `tsconfig.json` adds `strict`, `noUncheckedIndexedAccess`, `noUnusedLocals`/`noUnusedParameters`, and Angular `strictTemplates`, with extended diagnostics treated as errors.
- **Formatting ownership:** ESLint formats `.ts` files. Prettier formats HTML/SCSS/CSS only (`npm run format`), because Prettier would collapse the one-per-line wrapping. `.vscode/settings.json` applies both on save.
- **NgRx typing patterns:**
  - Effects are typed as `FunctionalEffect`.
  - Derived selectors are `MemoizedSelector<object, T>` constants in `*.feature.ts`.
  - Feature selectors are destructured with `: typeof xFeature`.
  - Action payloads are inline `props<{ … }>()` types (see `shop.actions.ts`).
  - Stores are injected as `inject<Store<AppState>>(Store)`.

## Mocked services

These return local data until a backend exists. Each has a note on the endpoint it should call:

- `ReviewsService` (`features/reviews/`): testimonials and the listing rating from `GET /api/reviews` (#245), which reads `reviews.json` from the content container until Google's reviews API replaces it (#37)
- `SmsSignupService`: text-alert opt-in

`AvailabilityService` (`GET /api/bookings/availability`) and `BookingService` (`POST /api/bookings`) are real since #41. `GalleryService` is real too: it calls the anonymous `GET /api/gallery` (#204), in the browser only, so the prerendered page never holds a stale gallery. The API lists the media container's `gallery/` folder, so supported images show as uploaded, newest first, with alt text from the file name (BR-34). `AnnouncementsService` is real too: it calls the anonymous `GET /api/announcements`, in the browser only, and the API returns only the announcements active today on the shop's clock with checked fields and sanitized `bodyHtml` (BR-30 to BR-33), so the UI does no date filtering; the service only gives each button its link kind. A failed request hides the section (BR-32). The browser reads storage only for the images, which is why the CSP keeps the media origin in `img-src` and not in `connect-src`. The mocked Playwright suite answers both endpoints with made-up lists and serves a small WebP for the image URLs (`e2e/support/gallery.ts`, `announcements.ts` and `media.ts`).

## Not in this version yet

- **Scroll-scrubbed video background.** The wireframe plays 847 extracted frames (52 MB) on a canvas. `shared/components/backdrop` crossfades the 7 keyframe stills for now. The frame scrubber can replace it without touching the pages.
- **SSR / prerendering**

import { Route, Routes } from '@angular/router';
import { ConfirmationService } from 'primeng/api';
import * as adminRoutes from './features/admin/admin.routes';
import * as bookingRoutes from './features/booking/booking.routes';
import { HOME_ROUTES } from './features/home/home.routes';
import { RouteSeo } from './shared/models/route-seo.model';
import * as contact from './features/contact/contact';
import { leaveContactGuard } from './features/contact/guards/leave-contact.guard';
import * as accessibility from './pages/accessibility/accessibility';
import * as notFound from './pages/not-found/not-found';
import * as privacy from './pages/privacy/privacy';
import * as terms from './pages/terms/terms';
import * as textUpdates from './pages/text-updates/text-updates';

const homeSeo: RouteSeo = {
  title: '{shopName} · Barber in {city}',
  description: '{shopName} gives fresh, tailored cuts for the whole family in {city}. '
    + 'Check open times and hours, then book your cut online in under a minute.',
  isIndexed: true,
};

const privacySeo: RouteSeo = {
  title: 'Privacy policy · {shopName}',
  description: 'What {shopName} collects when you book online or visit the site, '
    + 'how your name and phone number are used, and how long they are kept.',
  isIndexed: true,
};

const termsSeo: RouteSeo = {
  title: 'Terms and conditions · {shopName}',
  description: 'The terms for booking online with {shopName}: how bookings, changes and cancellations work, '
    + 'and what to expect from booking texts and shop news texts.',
  isIndexed: true,
};

const textUpdatesSeo: RouteSeo = {
  title: 'Text updates · {shopName}',
  description: 'Get news from {shopName} by text: openings, closures, special hours and offers. '
    + 'Optional, separate from booking texts, and you can reply STOP any time.',
  isIndexed: true,
};

const accessibilitySeo: RouteSeo = {
  title: 'Accessibility · {shopName}',
  description: 'How {shopName} works to keep this website usable for everyone, '
    + 'the standard we aim for, and how to tell us about a problem you run into.',
  isIndexed: true,
};

const contactSeo: RouteSeo = {
  title: 'Contact · {shopName}',
  description: 'Ask {shopName} a question, report a problem with the site or a booking, or leave feedback. '
    + 'You can also call, text or book on Square.',
  isIndexed: true,
};

const notFoundSeo: RouteSeo = {
  title: 'Page not found · {shopName}',
  description: 'That page is not here. Head back to the {shopName} home page, '
    + 'book a cut online in under a minute, or book on Square instead.',
  isIndexed: false,
};

const notFoundRoute: Route = {
  data: { seo: notFoundSeo },
  loadComponent: (): Promise<typeof notFound.NotFound> =>
    import('./pages/not-found/not-found').then((m: typeof notFound): typeof notFound.NotFound => m.NotFound),
};

/**
 * Home is the prerendered landing page, so its code ships with the app instead of a second download before a click
 * can navigate. Other features lazy-load. Each feature's routes register its store slice.
 */
export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    data: { seo: homeSeo },
    children: HOME_ROUTES,
  },
  {
    path: 'book',
    loadChildren: (): Promise<Routes> =>
      import('./features/booking/booking.routes').then((m: typeof bookingRoutes): Routes => m.BOOKING_ROUTES),
  },
  {
    path: 'admin',
    loadChildren: (): Promise<Routes> =>
      import('./features/admin/admin.routes').then((m: typeof adminRoutes): Routes => m.ADMIN_ROUTES),
  },
  {
    path: 'privacy',
    data: { seo: privacySeo },
    loadComponent: (): Promise<typeof privacy.Privacy> =>
      import('./pages/privacy/privacy').then((m: typeof privacy): typeof privacy.Privacy => m.Privacy),
  },
  {
    path: 'terms',
    data: { seo: termsSeo },
    loadComponent: (): Promise<typeof terms.Terms> =>
      import('./pages/terms/terms').then((m: typeof terms): typeof terms.Terms => m.Terms),
  },
  {
    path: 'text-updates',
    data: { seo: textUpdatesSeo },
    loadComponent: (): Promise<typeof textUpdates.TextUpdates> =>
      import('./pages/text-updates/text-updates')
        .then((m: typeof textUpdates): typeof textUpdates.TextUpdates => m.TextUpdates),
  },
  {
    path: 'accessibility',
    data: { seo: accessibilitySeo },
    loadComponent: (): Promise<typeof accessibility.Accessibility> =>
      import('./pages/accessibility/accessibility')
        .then((m: typeof accessibility): typeof accessibility.Accessibility => m.Accessibility),
  },
  {
    path: 'contact',
    data: { seo: contactSeo },
    providers: [ConfirmationService],
    canDeactivate: [leaveContactGuard],
    loadComponent: (): Promise<typeof contact.Contact> =>
      import('./features/contact/contact').then((m: typeof contact): typeof contact.Contact => m.Contact),
  },
  { path: '404', ...notFoundRoute },
  { path: '**', ...notFoundRoute },
];

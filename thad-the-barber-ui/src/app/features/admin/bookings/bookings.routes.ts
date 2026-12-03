import { Routes } from '@angular/router';
import { provideEffects } from '@ngrx/effects';
import { provideState } from '@ngrx/store';
import { RouteSeo } from '../../../shared/models/route-seo.model';
import { BookingsCalendar } from './pages/bookings-calendar/bookings-calendar';
import * as adminBookingsEffects from './state/admin-bookings.effects';
import { adminBookingsFeature } from './state/admin-bookings.feature';

/** Not shown to search engines; the server sends `noindex` for `/admin` too. */
const bookingsSeo: RouteSeo = {
  title: 'Admin bookings · {shopName}',
  description: 'The owner’s calendar of every booking at {shopName}, where he books, moves and cancels. '
    + 'This area is not shown in search results.',
  isIndexed: false,
};

// The slice and effects register once for the Bookings page, under the admin guard and shell.
export const ADMIN_BOOKINGS_ROUTES: Routes = [
  {
    path: '',
    providers: [
      provideState(adminBookingsFeature),
      provideEffects(adminBookingsEffects),
    ],
    children: [
      {
        path: '',
        pathMatch: 'full',
        data: { seo: bookingsSeo },
        component: BookingsCalendar,
      },
    ],
  },
];

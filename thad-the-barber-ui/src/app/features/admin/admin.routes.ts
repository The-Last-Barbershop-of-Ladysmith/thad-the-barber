import { inject, provideEnvironmentInitializer } from '@angular/core';
import { Routes } from '@angular/router';
import { provideEffects } from '@ngrx/effects';
import { provideState } from '@ngrx/store';
import { RouteSeo } from '../../shared/models/route-seo.model';
import { AdminShell } from './components/admin-shell/admin-shell';
import { adminGuard, signInGuard } from './guards/admin.guard';
import { Overview } from './pages/overview/overview';
import { AdminSessionStorage } from './services/admin-session-storage';
import { SignIn } from './pages/sign-in/sign-in';
import * as adminEffects from './state/admin.effects';
import { adminFeature } from './state/admin.feature';

/** Never for search engines: `/admin` is left out of the sitemap, and the server sends `noindex` for it too. */
const signInSeo: RouteSeo = {
  title: 'Admin sign in · {shopName}',
  description: 'Sign in with Google to manage {shopName}’s announcements and gallery. '
    + 'This area is for the shop owner only and is not shown in search results.',
  isIndexed: false,
};

const overviewSeo: RouteSeo = {
  title: 'Admin overview · {shopName}',
  description: 'The owner’s overview of {shopName}’s announcements and gallery, once signed in with Google. '
    + 'This area is not shown in search results.',
  isIndexed: false,
};

// The admin slice and effects register once for /admin; the sign-in page is at /admin and everything else is behind
// the guard, inside the shell.
export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    providers: [
      // Before any admin page asks for the token, so a sign-in kept in the tab is picked up first.
      provideEnvironmentInitializer((): void => {
        inject(AdminSessionStorage);
      }),
      provideState(adminFeature),
      provideEffects(adminEffects),
    ],
    children: [
      {
        path: '',
        pathMatch: 'full',
        data: { seo: signInSeo },
        canActivate: [signInGuard],
        component: SignIn,
      },
      {
        path: '',
        component: AdminShell,
        canActivate: [adminGuard],
        children: [
          {
            path: 'announcements',
            loadChildren: (): Promise<Routes> => import('./announcements/admin-announcements.routes')
              .then((module: { ADMIN_ANNOUNCEMENTS_ROUTES: Routes; }): Routes => module.ADMIN_ANNOUNCEMENTS_ROUTES),
          },
          {
            path: 'shop',
            loadChildren: (): Promise<Routes> => import('./shop/admin-shop.routes')
              .then((module: { ADMIN_SHOP_ROUTES: Routes; }): Routes => module.ADMIN_SHOP_ROUTES),
          },
          {
            path: 'bookings',
            loadChildren: (): Promise<Routes> => import('./bookings/bookings.routes')
              .then((module: { ADMIN_BOOKINGS_ROUTES: Routes; }): Routes => module.ADMIN_BOOKINGS_ROUTES),
          },
          {
            path: 'gallery',
            loadChildren: (): Promise<Routes> => import('./gallery/admin-gallery.routes')
              .then((module: { ADMIN_GALLERY_ROUTES: Routes; }): Routes => module.ADMIN_GALLERY_ROUTES),
          },
          {
            path: 'overview',
            data: { seo: overviewSeo },
            component: Overview,
          },
        ],
      },
    ],
  },
];

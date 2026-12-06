import { DOCUMENT } from '@angular/common';
import {
  EnvironmentProviders,
  afterNextRender,
  inject,
  makeEnvironmentProviders,
  provideAppInitializer,
} from '@angular/core';

interface TagManagerWindow extends Window {
  dataLayer?: unknown[];
}

/**
 * Google Tag Manager, the container the shop's analytics tags run from. Loads after the first render so it never
 * delays the page, and only where the environment has a container ID. The admin pages never load it. The script
 * is allowed by the CSP's `strict-dynamic`, because the app's own nonced bundle adds it.
 */
export function provideTagManager(googleTagManagerId: string): EnvironmentProviders {
  if (!googleTagManagerId) {
    return makeEnvironmentProviders([]);
  }
  return makeEnvironmentProviders([
    provideAppInitializer((): void => {
      const document: Document = inject(DOCUMENT);
      afterNextRender(
        (): void => {
          if (document.location.pathname.startsWith('/admin')) {
            return;
          }
          const tagManagerWindow: TagManagerWindow = window;
          tagManagerWindow.dataLayer = tagManagerWindow.dataLayer ?? [];
          tagManagerWindow.dataLayer.push({
            'gtm.start': Date.now(),
            event: 'gtm.js',
          });
          const script: HTMLScriptElement = document.createElement('script');
          script.async = true;
          script.src = `https://www.googletagmanager.com/gtm.js?id=${encodeURIComponent(googleTagManagerId)}`;
          document.head.appendChild(script);
        },
      );
    }),
  ]);
}

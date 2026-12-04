import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideTagManager } from './provide-tag-manager';

const CONTAINER_ID: string = 'GTM-TEST123';
const TAG_MANAGER_SCRIPT: string = 'script[src^="https://www.googletagmanager.com/gtm.js"]';

interface TagManagerWindow extends Window {
  dataLayer?: unknown[];
}

describe(
  'provideTagManager',
  (): void => {
    function start(googleTagManagerId: string): void {
      TestBed.configureTestingModule({ providers: [provideTagManager(googleTagManagerId)] });
      TestBed.inject(ApplicationRef).tick();
    }

    function tagManagerScripts(): NodeListOf<HTMLScriptElement> {
      return document.head.querySelectorAll<HTMLScriptElement>(TAG_MANAGER_SCRIPT);
    }

    afterEach((): void => {
      tagManagerScripts().forEach((script: HTMLScriptElement): void => {
        script.remove();
      });
      (window as TagManagerWindow).dataLayer = undefined;
      window.history.replaceState(
        null,
        '',
        '/',
      );
    });

    it(
      'adds nothing when the environment has no container ID',
      (): void => {
        start('');

        expect(tagManagerScripts()).toHaveLength(0);
        expect((window as TagManagerWindow).dataLayer).toBeUndefined();
      },
    );

    it(
      'loads the container once, async, and starts the data layer',
      (): void => {
        start(CONTAINER_ID);

        const scripts: NodeListOf<HTMLScriptElement> = tagManagerScripts();
        expect(scripts).toHaveLength(1);
        expect(scripts[0]?.src).toBe(`https://www.googletagmanager.com/gtm.js?id=${CONTAINER_ID}`);
        expect(scripts[0]?.async).toBe(true);
        expect((window as TagManagerWindow).dataLayer?.[0]).toMatchObject({ event: 'gtm.js' });
      },
    );

    it(
      'does not load on an admin page',
      (): void => {
        window.history.replaceState(
          null,
          '',
          '/admin/shop',
        );

        start(CONTAINER_ID);

        expect(tagManagerScripts()).toHaveLength(0);
      },
    );
  },
);

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot } from '@angular/router';
import { Confirmation, ConfirmationService } from 'primeng/api';
import { ContactLeaveConfirmable } from '../models/contact-leave-confirmable.model';
import { leaveContactGuard } from './leave-contact.guard';

describe(
  'leaveContactGuard',
  (): void => {
    let asked: Confirmation | null;

    function leave(page: ContactLeaveConfirmable): boolean | Promise<boolean> {
      const state: RouterStateSnapshot = {} as unknown as RouterStateSnapshot;
      return TestBed.runInInjectionContext((): boolean | Promise<boolean> => leaveContactGuard(
        page,
        {} as unknown as ActivatedRouteSnapshot,
        state,
        state,
      ) as boolean | Promise<boolean>);
    }

    function pageWith(
      hasUnsentDraft: boolean,
      isSending: boolean = false,
    ): ContactLeaveConfirmable {
      return {
        hasUnsentDraft: signal(hasUnsentDraft),
        isSending: signal(isSending),
      };
    }

    beforeEach((): void => {
      asked = null;
      TestBed.configureTestingModule({ providers: [ConfirmationService] });
      TestBed.inject(ConfirmationService).requireConfirmation$.subscribe((confirmation: Confirmation | null): void => {
        asked = confirmation;
      });
    });

    it(
      'lets the visitor leave without asking when there is no draft',
      (): void => {
        expect(leave(pageWith(false))).toBe(true);
        expect(asked).toBeNull();
      },
    );

    it(
      'keeps the visitor on the page, without asking, while a message is sent',
      (): void => {
        expect(leave(pageWith(
          true,
          true,
        ))).toBe(false);
        expect(asked).toBeNull();
      },
    );

    it(
      'asks about an unsent draft, with staying as the default',
      async (): Promise<void> => {
        const outcome: Promise<boolean> = leave(pageWith(true)) as Promise<boolean>;

        expect(asked?.key).toBe('leave-contact');
        expect(asked?.defaultFocus).toBe('reject');
        asked?.accept?.();
        expect(await outcome).toBe(true);
      },
    );

    it(
      'stays when the visitor chooses to keep writing',
      async (): Promise<void> => {
        const outcome: Promise<boolean> = leave(pageWith(true)) as Promise<boolean>;

        asked?.reject?.();

        expect(await outcome).toBe(false);
      },
    );
  },
);

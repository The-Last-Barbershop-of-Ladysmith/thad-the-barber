import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { ConfirmationService } from 'primeng/api';
import { ContactLeaveConfirmable } from '../models/contact-leave-confirmable.model';

/** Holds the visitor on the page while a message is sent; otherwise asks before an unsent draft is thrown away. */
export const leaveContactGuard: CanDeactivateFn<ContactLeaveConfirmable> =
  (contactPage: ContactLeaveConfirmable): boolean | Promise<boolean> => {
    if (contactPage.isSending()) {
      return false;
    }
    if (!contactPage.hasUnsentDraft()) {
      return true;
    }
    const confirmationService: ConfirmationService = inject(ConfirmationService);
    return new Promise<boolean>((resolve: (canLeave: boolean) => void): void => {
      confirmationService.confirm({
        key: 'leave-contact',
        header: 'Leave without sending?',
        message: 'Your message hasn’t been sent. If you leave, it and any photos you chose will be lost.',
        rejectButtonProps: { label: 'Keep writing' },
        acceptButtonProps: {
          label: 'Leave',
          severity: 'secondary',
          outlined: true,
        },
        defaultFocus: 'reject',
        closeOnEscape: true,
        accept: (): void => {
          resolve(true);
        },
        reject: (): void => {
          resolve(false);
        },
      });
    });
  };

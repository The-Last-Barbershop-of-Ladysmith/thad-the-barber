import { CanDeactivateFn } from '@angular/router';
import { confirmLeave } from '../../../shared/utils/confirm-leave.utils';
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
    return confirmLeave({
      key: 'leave-contact',
      header: 'Leave without sending?',
      message: 'Your message hasn’t been sent. If you leave, it and any photos you chose will be lost.',
      stayLabel: 'Keep writing',
    });
  };

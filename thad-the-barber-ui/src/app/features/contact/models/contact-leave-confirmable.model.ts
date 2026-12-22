import { Signal } from '@angular/core';

export interface ContactLeaveConfirmable {
  hasUnsentDraft: Signal<boolean>;
  isSending: Signal<boolean>;
}

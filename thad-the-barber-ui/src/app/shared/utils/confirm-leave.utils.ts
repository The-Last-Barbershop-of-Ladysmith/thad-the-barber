import { inject } from '@angular/core';
import { ConfirmationService } from 'primeng/api';

interface LeaveQuestion {
  key: string;
  header: string;
  message: string;
  stayLabel: string;
}

/**
 * Asks in the page's `p-confirmdialog` with that key; staying is the default and Escape stays too. Call it in an
 * injection context.
 */
export function confirmLeave({
  key,
  header,
  message,
  stayLabel,
}: LeaveQuestion): Promise<boolean> {
  const confirmationService: ConfirmationService = inject(ConfirmationService);
  return new Promise<boolean>((resolve: (canLeave: boolean) => void): void => {
    confirmationService.confirm({
      key,
      header,
      message,
      rejectButtonProps: { label: stayLabel },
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
}

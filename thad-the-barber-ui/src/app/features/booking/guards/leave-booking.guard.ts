import { CanDeactivateFn } from '@angular/router';
import { confirmLeave } from '../../../shared/utils/confirm-leave.utils';
import { LeaveConfirmable } from '../models/leave-confirmable.model';

interface LeaveQuestion {
  header: string;
  message: string;
  stayLabel: string;
}

const LEAVE_BOOKING: LeaveQuestion = {
  header: 'Leave without booking?',
  message: 'Your booking isn’t confirmed yet, so the time you picked isn’t held for you. If you leave, you’ll start over.',
  stayLabel: 'Keep booking',
};

const LEAVE_RESCHEDULING: LeaveQuestion = {
  header: 'Leave without moving?',
  message: 'Your appointment stays at its current time. The new time you picked isn’t held for you.',
  stayLabel: 'Keep rescheduling',
};

/**
 * Holds the customer on the page while a booking or move is sent, so its outcome always shows there; otherwise asks in
 * the page's `p-confirmdialog` (#210), where staying is the default and Escape stays too.
 */
export const leaveBookingGuard: CanDeactivateFn<LeaveConfirmable> =
  (bookingPage: LeaveConfirmable): boolean | Promise<boolean> => {
    if (bookingPage.isSubmitting()) {
      return false;
    }
    if (!bookingPage.hasUnconfirmedPick()) {
      return true;
    }
    const leaveQuestion: LeaveQuestion = bookingPage.isRescheduling() ? LEAVE_RESCHEDULING : LEAVE_BOOKING;
    return confirmLeave({
      key: 'leave-booking',
      ...leaveQuestion,
    });
  };

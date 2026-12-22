import { ChangeDetectionStrategy, Component, Signal, computed, effect, inject, untracked } from '@angular/core';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { DrawerModule } from 'primeng/drawer';
import {
  formatLongDate,
  formatMinutes,
  fromIsoDate,
  toIsoDateIn,
  weekTimeIn,
} from '../../../../../shared/utils/date.utils';
import { AppState } from '../../../../../store/app.state';
import { AdminBookingDto } from '../../dtos/admin-booking.dto';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { BookingOutcome } from '../../models/booking-outcome.model';
import { CalendarPanel } from '../../models/calendar-panel.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';
import { cleanName } from '../../utils/customer.utils';
import { TimeOffOutcome } from '../../models/time-off-outcome.model';
import { TimeOffOutcomeKind } from '../../models/time-off-outcome-kind.model';
import { BlockTime } from '../block-time/block-time';
import { BookCustomer } from '../book-customer/book-customer';
import { BookingDetails } from '../booking-details/booking-details';
import { LinkCalendar } from '../link-calendar/link-calendar';
import { MoveBooking } from '../move-booking/move-booking';
import { TimeOffDetails } from '../time-off-details/time-off-details';

const TITLES: Record<CalendarPanel, string> = {
  [CalendarPanel.None]: '',
  [CalendarPanel.Book]: 'Book a customer',
  [CalendarPanel.Details]: 'Booking',
  [CalendarPanel.Move]: 'Move booking',
  [CalendarPanel.Result]: 'Done',
  [CalendarPanel.LinkCalendar]: 'Link your calendar',
  [CalendarPanel.BlockTime]: 'Block time',
  [CalendarPanel.TimeOff]: 'Time off',
  [CalendarPanel.TimeOffResult]: 'Done',
};

/** The sheet over the calendar: a frosted bottom sheet on phones, a floating side sheet on wide screens. */
@Component({
  selector: 'app-calendar-sheet',
  imports: [
    ButtonModule,
    DrawerModule,
    BlockTime,
    BookCustomer,
    BookingDetails,
    LinkCalendar,
    MoveBooking,
    TimeOffDetails,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './calendar-sheet.html',
})
export class CalendarSheet {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  private readonly outcome: Signal<BookingOutcome | null> = this.store.selectSignal(adminBookingsFeature.selectOutcome);
  private readonly timeOffOutcome: Signal<TimeOffOutcome | null> = this.store.selectSignal(adminBookingsFeature.selectTimeOffOutcome);
  private readonly booked: Signal<AdminBookingDto | null> = this.store.selectSignal(adminBookingsFeature.selectBooked);
  private readonly error: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectSubmitError);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly panels: typeof CalendarPanel = CalendarPanel;
  protected readonly result: Signal<BookingOutcome | null> = this.outcome;
  protected readonly timeOffResult: Signal<TimeOffOutcome | null> = this.timeOffOutcome;
  protected readonly timeOffKinds: typeof TimeOffOutcomeKind = TimeOffOutcomeKind;
  protected readonly position: Signal<'bottom' | 'right'> = computed(
    (): 'bottom' | 'right' => (this.state.isPhone() ? 'bottom' : 'right'),
  );
  protected readonly title: Signal<string> = computed((): string => TITLES[this.state.panel()]);

  constructor() {
    effect((): void => {
      if (this.outcome() !== null) {
        untracked((): void => {
          this.state.showResult();
        });
      }
    });
    effect((): void => {
      if (this.timeOffOutcome() !== null) {
        untracked((): void => {
          this.state.showTimeOffResult();
        });
      }
    });
    effect((): void => {
      const booked: AdminBookingDto | null = this.booked();
      if (booked !== null) {
        untracked((): void => {
          this.state.markJustBooked(booked.id);
        });
      }
    });
    effect((): void => {
      if (this.error() === AdminBookingsError.SlotTaken && this.state.panel() === CalendarPanel.Move) {
        untracked((): void => {
          this.state.chooseAnotherMoveTime();
        });
      }
    });
  }

  protected whoWhen(outcome: BookingOutcome): string {
    const date: Date = new Date(outcome.startAt);
    const day: string = formatLongDate(fromIsoDate(toIsoDateIn(this.state.timeZone(), date)));
    return `${cleanName(outcome.name)} is on ${day} at ${formatMinutes(weekTimeIn(this.state.timeZone(), date).minutes)}`;
  }

  protected cancelledText(outcome: BookingOutcome): string {
    const date: Date = new Date(outcome.startAt);
    const day: string = formatLongDate(fromIsoDate(toIsoDateIn(this.state.timeZone(), date)));
    return `${cleanName(outcome.name)}’s time on ${day} at ${formatMinutes(weekTimeIn(this.state.timeZone(), date).minutes)} is open again.`;
  }

  protected timeOffText(outcome: TimeOffOutcome): string {
    if (outcome.kind === TimeOffOutcomeKind.Unblocked) {
      return 'The time is open for booking again.';
    }
    if (outcome.count === 0) {
      return 'Nothing was blocked: those times are closed or already off.';
    }
    return `${outcome.count} ${outcome.count === 1 ? 'time is' : 'times are'} now off. Customers can’t book ${outcome.count === 1 ? 'it' : 'them'}.`;
  }

  protected onVisible(isVisible: boolean): void {
    if (!isVisible) {
      this.close();
    }
  }

  protected close(): void {
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
    this.state.closePanel();
  }
}

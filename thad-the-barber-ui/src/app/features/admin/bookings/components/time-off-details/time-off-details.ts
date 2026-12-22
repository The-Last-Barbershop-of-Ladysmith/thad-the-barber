import { ChangeDetectionStrategy, Component, Signal, computed, inject } from '@angular/core';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { formatLongDate, formatMinutes, fromIsoDate } from '../../../../../shared/utils/date.utils';
import { AppState } from '../../../../../store/app.state';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { TimeOffRun } from '../../models/time-off-run.model';
import { TimeOffSelection } from '../../models/time-off-selection.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';

/** One blocked stretch of a day, and the buttons that open it (or the whole day) for booking again. */
@Component({
  selector: 'app-time-off-details',
  imports: [ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './time-off-details.html',
})
export class TimeOffDetails {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly isSubmitting: Signal<boolean> = this.store.selectSignal(adminBookingsFeature.selectIsSubmitting);
  protected readonly error: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectSubmitError);
  protected readonly dayRuns: Signal<TimeOffRun[]> = computed(
    (): TimeOffRun[] => this.state.summaryOf(this.state.timeOffSelection()?.day ?? '').timeOff,
  );
  protected readonly hasMoreThanOneRun: Signal<boolean> = computed((): boolean => this.dayRuns().length > 1);

  protected day(selection: TimeOffSelection): string {
    return formatLongDate(fromIsoDate(selection.day));
  }

  protected range(selection: TimeOffSelection): string {
    const start: number = selection.run.minutes;
    return `${formatMinutes(start)} to ${formatMinutes(start + selection.run.durationMinutes)}, shop time`;
  }

  protected unblockThis(selection: TimeOffSelection): void {
    this.store.dispatch(AdminBookingsActions.AdminTimeOffUnblock({ bookingIds: selection.run.bookingIds }));
  }

  protected unblockDay(): void {
    this.store.dispatch(AdminBookingsActions.AdminTimeOffUnblock({
      bookingIds: this.dayRuns().flatMap((run: TimeOffRun): string[] => run.bookingIds),
    }));
  }
}

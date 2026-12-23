import { ChangeDetectionStrategy, Component, Signal, computed, inject } from '@angular/core';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { formatLongDate, formatMinutes, formatMonthDay, fromIsoDate } from '../../../../../shared/utils/date.utils';
import { AppState } from '../../../../../store/app.state';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { TimeOffRun } from '../../models/time-off-run.model';
import { TimeOffSelection } from '../../models/time-off-selection.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';
import { toDaysOffInARow } from '../../utils/time-off.utils';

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
  protected readonly daysInARow: Signal<string[]> = computed(
    (): string[] => toDaysOffInARow(
      this.state.timeOffSelection()?.day ?? '',
      (day: string): boolean => this.state.summaryOf(day).timeOff.length > 0,
    ),
  );
  protected readonly hasSeveralDaysInARow: Signal<boolean> = computed((): boolean => this.daysInARow().length > 1);

  constructor() {
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
  }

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

  protected daysInARowLabel(): string {
    const days: string[] = this.daysInARow();
    return `${formatMonthDay(fromIsoDate(days[0] ?? ''))} to ${formatMonthDay(fromIsoDate(days[days.length - 1] ?? ''))}`;
  }

  protected unblockDaysInARow(): void {
    this.unblock(this.daysInARow());
  }

  protected unblockDay(): void {
    this.unblock([this.state.timeOffSelection()?.day ?? '']);
  }

  private unblock(days: string[]): void {
    this.store.dispatch(AdminBookingsActions.AdminTimeOffUnblock({
      bookingIds: days.flatMap(
        (day: string): string[] => this.state.summaryOf(day).timeOff.flatMap((run: TimeOffRun): string[] => run.bookingIds),
      ),
    }));
  }
}

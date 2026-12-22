import {
  ChangeDetectionStrategy,
  Component,
  InputSignal,
  Signal,
  WritableSignal,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { DatePickerModule } from 'primeng/datepicker';
import { ProgressSpinnerModule } from 'primeng/progressspinner';
import { DatePickerDateMeta, DatePickerMonthChangeEvent } from 'primeng/types/datepicker';
import { FILLING_UP_BELOW } from '../../../../core/config/booking-dates';
import { NoticeMessage } from '../../../../shared/components/notice-message/notice-message';
import { Notice } from '../../../../shared/models/notice.model';
import { PhoneLinks } from '../../../../shared/models/phone-links.model';
import { addDays, fromIsoDate, toIsoDate } from '../../../../shared/utils/date.utils';
import { AppState } from '../../../../store/app.state';
import { BookingSettings } from '../../../shop/models/booking-settings.model';
import { shopFeature } from '../../../shop/state/shop.feature';
import { DateRange } from '../../models/date-range.model';
import { DayRange } from '../../models/day-range.model';
import * as BookingActions from '../../state/booking.actions';
import { bookingFeature } from '../../state/booking.feature';
import { isFillingUp, toBookingWindow, toMonthRange } from '../../utils/booking-time.utils';

@Component({
  selector: 'app-date-step',
  imports: [
    ReactiveFormsModule,
    DatePickerModule,
    ProgressSpinnerModule,
    NoticeMessage,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './date-step.html',
  styleUrl: './date-step.scss',
})
export class DateStep {
  readonly dateControl: InputSignal<FormControl<string | null>> = input.required<FormControl<string | null>>();

  protected readonly fillingUpBelow: number = FILLING_UP_BELOW;

  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  protected readonly phone: Signal<PhoneLinks> = this.store.selectSignal(shopFeature.selectPhoneLinks);
  private readonly bookingSettings: Signal<BookingSettings | null> =
    this.store.selectSignal(shopFeature.selectBookingSettings);
  private readonly timeZone: Signal<string | null> = this.store.selectSignal(shopFeature.selectTimeZone);
  private readonly dayRange: Signal<DayRange | null> =
    this.store.selectSignal(bookingFeature.selectDayRange);
  protected readonly isLoading: Signal<boolean> = this.store.selectSignal(bookingFeature.selectIsLoading);
  protected readonly notice: Signal<Notice | null> = this.store.selectSignal(bookingFeature.selectNotice);
  private readonly openTimeCounts: Signal<Map<string, number>> =
    this.store.selectSignal(bookingFeature.selectOpenTimeCounts);

  protected readonly bookingWindow: Signal<DateRange | null> = computed((): DateRange | null =>
    toBookingWindow(this.bookingSettings(), this.timeZone()));

  private readonly viewedMonth: WritableSignal<Date | null> = signal<Date | null>(null);

  // The picker opens on the shop's today, not the visitor's, then on whichever month they page to. It re-applies this
  // date whenever the closed days change, so it has to follow the paging or it would snap the view back.
  protected readonly defaultDate: Signal<Date | undefined> = computed((): Date | undefined =>
    this.viewedMonth() ?? this.bookingWindow()?.min);

  // Every day of the month in view that isn't open, so only open days can be picked; all of them while it loads.
  protected readonly closedDates: Signal<Date[]> = computed((): Date[] => {
    const dayRange: DayRange | null = this.dayRange();
    const closedDates: Date[] = [];
    if (!dayRange) {
      return closedDates;
    }
    for (
      let day: Date = fromIsoDate(dayRange.firstDay);
      toIsoDate(day) <= dayRange.lastDay;
      day = addDays(day, 1)
    ) {
      if (!this.openTimeCounts().has(toIsoDate(day))) {
        closedDates.push(day);
      }
    }
    return closedDates;
  });

  // Follow the month or year in view, not the month whose days were loaded: paging by year reaches a month without
  // loading it, and a month that was never loaded would keep the arrows locked.
  protected readonly isFirstMonth: Signal<boolean> = computed((): boolean => {
    const bookingWindow: DateRange | null = this.bookingWindow();
    const monthInView: Date | undefined = this.defaultDate();
    return !bookingWindow || !monthInView || this.monthNumber(monthInView) <= this.monthNumber(bookingWindow.min);
  });

  protected readonly isLastMonth: Signal<boolean> = computed((): boolean => {
    const bookingWindow: DateRange | null = this.bookingWindow();
    const monthInView: Date | undefined = this.defaultDate();
    return !bookingWindow || !monthInView || this.monthNumber(monthInView) >= this.monthNumber(bookingWindow.max);
  });

  protected isFillingUp({
    year,
    month,
    day,
  }: DatePickerDateMeta): boolean {
    return isFillingUp(this.openTimeCounts().get(toIsoDate(new Date(
      year,
      month,
      day,
    ))) ?? 0);
  }

  protected reloadMonth(): void {
    const dayRange: DayRange | null = this.dayRange();
    if (dayRange) {
      this.store.dispatch(BookingActions.AvailabilityRequest({ dayRange }));
    }
  }

  protected showYear({ year, month }: DatePickerMonthChangeEvent): void {
    if (!year || !month) {
      return;
    }
    this.viewedMonth.set(new Date(
      year,
      month - 1,
      1,
    ));
  }

  // The API refuses a month wholly outside the booking window, which keyboard paging could still reach.
  protected showMonth({ year, month }: DatePickerMonthChangeEvent): void {
    const bookingWindow: DateRange | null = this.bookingWindow();
    if (!year || !month || !bookingWindow) {
      return;
    }
    this.viewedMonth.set(new Date(
      year,
      month - 1,
      1,
    ));
    const dayRange: DayRange = toMonthRange(year, month);
    const isInWindow: boolean = dayRange.lastDay >= toIsoDate(bookingWindow.min)
      && dayRange.firstDay <= toIsoDate(bookingWindow.max);
    if (isInWindow) {
      this.store.dispatch(BookingActions.AvailabilityRequest({ dayRange }));
    }
  }

  private monthNumber(date: Date): number {
    return date.getFullYear() * 12 + date.getMonth();
  }
}

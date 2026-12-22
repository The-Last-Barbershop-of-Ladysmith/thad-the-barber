import { ChangeDetectionStrategy, Component, Signal, computed, inject } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import { formatLongDate, formatMinutes, fromIsoDate } from '../../../../../shared/utils/date.utils';
import { toPhoneLinks } from '../../../../../shared/utils/phone.utils';
import { WEEKDAY_NAMES, WEEK_FROM_SUNDAY } from '../../../../../shared/utils/weekday.utils';
import { Weekday } from '../../../../../shared/models/weekday.model';
import { FILLING_UP_BELOW } from '../../config/bookings-paths';
import { CalendarPanel } from '../../models/calendar-panel.model';
import { DaySummary } from '../../models/day-summary.model';
import { OpenSlot } from '../../models/open-slot.model';
import { SlotBooking } from '../../models/slot-booking.model';
import { TimeOffRun } from '../../models/time-off-run.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import { monthDays, monthLead } from '../../utils/calendar.utils';
import { cleanName } from '../../utils/customer.utils';
import { BookCustomer } from '../book-customer/book-customer';
import { Store } from '@ngrx/store';
import { AppState } from '../../../../../store/app.state';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';

const MAX_DOTS: number = 6;

/** A row of the day's list: a booking or an open time, in clock order. */
interface DayRow {
  minutes: number;
  booking: SlotBooking | null;
  open: OpenSlot | null;
  timeOff: TimeOffRun | null;
}

/** Month: the days as a grid with counts, and the picked day's bookings and open times beside or under it. */
@Component({
  selector: 'app-month-view',
  imports: [ButtonModule, BookCustomer],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './month-view.html',
  styleUrl: './month-view.scss',
})
export class MonthView {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly weekdays: readonly Weekday[] = WEEK_FROM_SUNDAY;
  protected readonly lead: Signal<number[]> = computed(
    (): number[] => Array.from({ length: monthLead(this.state.anchor()) }, (_: unknown, index: number): number => index),
  );
  protected readonly days: Signal<string[]> = computed((): string[] => monthDays(this.state.anchor()));
  protected readonly isBooked: Signal<boolean> = computed(
    (): boolean => this.store.selectSignal(adminBookingsFeature.selectBooked)() !== null,
  );

  /** Booking inline in the list, not in a sheet: wide screens, and not while moving. */
  protected readonly isInline: Signal<boolean> = computed((): boolean => !this.state.isPhone() && this.state.moving() === null);

  protected readonly rows: Signal<DayRow[]> = computed((): DayRow[] => {
    const day: string | null = this.state.selectedDay();
    if (day === null) {
      return [];
    }
    const summary: DaySummary = this.state.summaryOf(day);
    return [
      ...summary.bookings.map((booking: SlotBooking): DayRow => ({
        minutes: booking.minutes,
        booking,
        open: null,
        timeOff: null,
      })),
      ...summary.openSlots.map((open: OpenSlot): DayRow => ({
        minutes: open.minutes,
        booking: null,
        open,
        timeOff: null,
      })),
      ...summary.timeOff.map((run: TimeOffRun): DayRow => ({
        minutes: run.minutes,
        booking: null,
        open: null,
        timeOff: run,
      })),
    ].sort((left: DayRow, right: DayRow): number => left.minutes - right.minutes);
  });

  protected weekdayName(weekday: Weekday): string {
    return WEEKDAY_NAMES[weekday];
  }

  protected weekdayLabel(weekday: Weekday): string {
    return this.state.isPhone() ? WEEKDAY_NAMES[weekday].charAt(0) : WEEKDAY_NAMES[weekday].slice(0, 3);
  }

  protected dayNumber(day: string): number {
    return fromIsoDate(day).getDate();
  }

  protected longDay(day: string): string {
    return formatLongDate(fromIsoDate(day));
  }

  protected summary(day: string): DaySummary {
    return this.state.summaryOf(day);
  }

  protected isClosed(day: string): boolean {
    const summary: DaySummary = this.summary(day);
    const isReachable: boolean = day >= this.state.today() && day <= this.state.lastDay();
    const isEmpty: boolean = summary.bookings.length === 0 && summary.openSlots.length === 0 && summary.timeOff.length === 0;
    return !isReachable || isEmpty;
  }

  protected isBlocked(day: string): boolean {
    const summary: DaySummary = this.summary(day);
    return !this.isClosed(day) && summary.bookings.length === 0 && summary.openSlots.length === 0;
  }

  protected timeOffEnd(run: TimeOffRun): string {
    return formatMinutes(run.minutes + run.durationMinutes);
  }

  protected seeTimeOff(run: TimeOffRun): void {
    this.state.seeTimeOff(this.state.selectedDay() ?? '', run);
  }

  protected isFilling(day: string): boolean {
    return !this.isClosed(day) && !this.isBlocked(day) && this.summary(day).openSlots.length < FILLING_UP_BELOW;
  }

  protected dots(day: string): number[] {
    return Array.from(
      { length: Math.min(this.summary(day).bookings.length, MAX_DOTS) },
      (_: unknown, index: number): number => index,
    );
  }

  protected ariaLabel(day: string): string {
    if (this.isClosed(day)) {
      return `${this.longDay(day)}, closed`;
    }
    if (this.isBlocked(day)) {
      return `${this.longDay(day)}, time off`;
    }
    const summary: DaySummary = this.summary(day);
    return `${this.longDay(day)}, ${summary.bookings.length} booked, ${summary.openSlots.length} open`;
  }

  protected time(minutes: number): string {
    return formatMinutes(minutes);
  }

  protected name(slot: SlotBooking): string {
    return cleanName(slot.booking.customer?.name ?? 'No customer');
  }

  protected phone(slot: SlotBooking): { display: string; tel: string; } | null {
    const phone: string | null | undefined = slot.booking.customer?.phone;
    return phone ? toPhoneLinks(phone) : null;
  }

  protected isMine(slot: SlotBooking): boolean {
    return this.state.justBooked().has(slot.booking.id);
  }

  protected isPicked(open: OpenSlot): boolean {
    return this.state.isOpenSlotPicked({
      day: this.state.selectedDay() ?? '',
      startAt: open.startAt,
      minutes: open.minutes,
    });
  }

  protected isBookPanel(): boolean {
    return this.state.panel() === CalendarPanel.Book;
  }

  protected pickOpen(open: OpenSlot): void {
    this.state.pickOpen(this.state.selectedDay() ?? '', open);
  }
}

import { ChangeDetectionStrategy, Component, Signal, computed, inject } from '@angular/core';
import { formatLongDate, formatMinutes, fromIsoDate } from '../../../../../shared/utils/date.utils';
import { WEEKDAY_SHORT_NAMES, WEEK_FROM_SUNDAY } from '../../../../../shared/utils/weekday.utils';
import { Weekday } from '../../../../../shared/models/weekday.model';
import { shopFeature } from '../../../../shop/state/shop.feature';
import { Store } from '@ngrx/store';
import { AppState } from '../../../../../store/app.state';
import { FILLING_UP_BELOW } from '../../config/bookings-paths';
import { AdminBookingDto } from '../../dtos/admin-booking.dto';
import { CalendarView } from '../../models/calendar-view.model';
import { DaySummary } from '../../models/day-summary.model';
import { OpenSlot } from '../../models/open-slot.model';
import { SlotBooking } from '../../models/slot-booking.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import { GridBounds, gridBounds, hoursOn, weekDays } from '../../utils/calendar.utils';
import { cleanName, firstName } from '../../utils/customer.utils';
import { fromTimeOfDay } from '../../../../../shared/utils/date.utils';

const MINUTES_PER_HOUR: number = 60;

/** An area of a day column outside the opening hours, in minutes from the top of the grid. */
interface OffArea {
  top: number;
  height: number;
}

interface DayColumn {
  summary: DaySummary;
  offAreas: OffArea[];
  offLabel: string | null;
  nowMinutes: number | null;
}

/** Week and Day: one column per day, the shop's hours down the side, bookings as blocks and open times as plus buttons. */
@Component({
  selector: 'app-time-grid',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './time-grid.html',
  styleUrl: './time-grid.scss',
})
export class TimeGrid {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly dayView: CalendarView = CalendarView.Day;
  protected readonly bounds: Signal<GridBounds> = computed((): GridBounds => gridBounds(this.state.hours()));
  protected readonly rows: Signal<number> = computed((): number => this.bounds().end - this.bounds().start);
  protected readonly days: Signal<string[]> = computed(
    (): string[] => (this.state.view() === CalendarView.Day ? [this.state.anchor()] : weekDays(this.state.anchor())),
  );
  protected readonly hourLabels: Signal<number[]> = computed((): number[] => {
    const labels: number[] = [];
    for (let minutes: number = this.bounds().start + MINUTES_PER_HOUR; minutes < this.bounds().end; minutes += MINUTES_PER_HOUR) {
      labels.push(minutes);
    }
    return labels;
  });
  protected readonly columns: Signal<DayColumn[]> = computed(
    (): DayColumn[] => this.days().map((day: string): DayColumn => this.toColumn(day)),
  );
  protected readonly weekStrip: Signal<string[]> = computed((): string[] => weekDays(this.state.anchor()));
  protected readonly slotMinutes: Signal<number> = computed(
    (): number => this.store.selectSignal(shopFeature.selectBookingSettings)()?.slotMinutes ?? 30,
  );

  protected offset(minutes: number): number {
    return minutes - this.bounds().start;
  }

  protected hourLabel(minutes: number): string {
    const hour: number = Math.floor(minutes / MINUTES_PER_HOUR);
    return `${((hour + 11) % 12) + 1}${hour >= 12 ? 'p' : 'a'}`;
  }

  protected dow(day: string): string {
    return WEEKDAY_SHORT_NAMES[WEEK_FROM_SUNDAY[fromIsoDate(day).getDay()] ?? Weekday.Sunday];
  }

  protected dayNumber(day: string): number {
    return fromIsoDate(day).getDate();
  }

  protected longDay(day: string): string {
    return formatLongDate(fromIsoDate(day));
  }

  protected time(minutes: number): string {
    return formatMinutes(minutes);
  }

  protected openCount(day: string): number {
    return this.state.summaryOf(day).openSlots.length;
  }

  protected isOff(day: string): boolean {
    const summary: DaySummary = this.state.summaryOf(day);
    return summary.openSlots.length === 0 && summary.bookings.length === 0 && summary.timeOff.length === 0;
  }

  protected isBlocked(day: string): boolean {
    const summary: DaySummary = this.state.summaryOf(day);
    return summary.openSlots.length === 0 && summary.bookings.length === 0 && summary.timeOff.length > 0;
  }

  protected isFilling(day: string): boolean {
    return !this.isOff(day) && this.openCount(day) < FILLING_UP_BELOW;
  }

  protected isReachable(day: string): boolean {
    return day >= this.state.today() && day <= this.state.lastDay();
  }

  protected shownName(slot: SlotBooking): string {
    const name: string = slot.booking.customer?.name ?? 'No customer';
    return this.state.view() === CalendarView.Day ? cleanName(name) : firstName(name);
  }

  protected isPicked(booking: AdminBookingDto): boolean {
    return this.state.detail()?.id === booking.id || this.state.moving()?.id === booking.id;
  }

  protected isMine(booking: AdminBookingDto): boolean {
    return this.state.justBooked().has(booking.id);
  }

  protected isOpenPicked(day: string, slot: OpenSlot): boolean {
    return this.state.isOpenSlotPicked({
      day,
      startAt: slot.startAt,
      minutes: slot.minutes,
    });
  }

  private toColumn(day: string): DayColumn {
    const summary: DaySummary = this.state.summaryOf(day);
    const hours: ReturnType<typeof hoursOn> = hoursOn(day, this.state.hours());
    const end: number = this.rows();
    const offAreas: OffArea[] = [];
    let offLabel: string | null = null;
    let nowMinutes: number | null = null;
    if (hours === null || !this.isReachable(day)) {
      offAreas.push({
        top: 0,
        height: end,
      });
      if (this.isReachable(day)) {
        offLabel = hours === null ? 'Closed' : 'Time off';
      }
    } else {
      const opens: number = fromTimeOfDay(hours.opens) - this.bounds().start;
      const closes: number = fromTimeOfDay(hours.closes) - this.bounds().start;
      offAreas.push({
        top: 0,
        height: opens,
      });
      offAreas.push({
        top: closes,
        height: end - closes,
      });
      if ((this.isOff(day) || this.isBlocked(day)) && summary.hasHours) {
        offLabel = 'Time off';
      }
    }
    if (day === this.state.today()) {
      nowMinutes = this.state.nowMinutes() - this.bounds().start;
    }
    return {
      summary,
      offAreas,
      offLabel,
      nowMinutes,
    };
  }
}

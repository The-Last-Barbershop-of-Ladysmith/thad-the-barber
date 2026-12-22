import { AvailableDay } from '../../../booking/dtos/available-day.dto';
import { DayRange } from '../../../booking/models/day-range.model';
import { ShopOpeningHours } from '../../../shop/models/shop-opening-hours.model';
import {
  addDays,
  formatMonthDay,
  formatShortDate,
  fromIsoDate,
  fromTimeOfDay,
  toIsoDate,
  toIsoDateIn,
  weekTimeIn,
} from '../../../../shared/utils/date.utils';
import { Weekday } from '../../../../shared/models/weekday.model';
import { WEEK_FROM_SUNDAY } from '../../../../shared/utils/weekday.utils';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { CalendarView } from '../models/calendar-view.model';
import { DaySummary } from '../models/day-summary.model';
import { OpenSlot } from '../models/open-slot.model';
import { SlotBooking } from '../models/slot-booking.model';
import { toTimeOffRuns } from './time-off.utils';

const MINUTES_PER_HOUR: number = 60;
const DEFAULT_GRID_START: number = 8 * MINUTES_PER_HOUR;
const DEFAULT_GRID_END: number = 18 * MINUTES_PER_HOUR;
const DAYS_PER_WEEK: number = 7;

/** The first and last minute the time grid draws, whole hours around every open weekday. */
export interface GridBounds {
  start: number;
  end: number;
}

/** The Sunday of the week holding `day`: weeks run Sunday to Saturday, like the month grid. */
export function startOfWeek(day: string): string {
  return toIsoDate(addDays(fromIsoDate(day), -fromIsoDate(day).getDay()));
}

export function weekDays(anchor: string): string[] {
  const start: Date = fromIsoDate(startOfWeek(anchor));
  return Array.from(
    { length: DAYS_PER_WEEK },
    (_: unknown, index: number): string => toIsoDate(addDays(start, index)),
  );
}

/** Day view shows one day; week and month views read their whole week or month, which is at most 31 days. */
export function visibleRange(view: CalendarView, anchor: string): DayRange {
  if (view === CalendarView.Day) {
    return {
      firstDay: anchor,
      lastDay: anchor,
    };
  }
  if (view === CalendarView.Week) {
    const days: string[] = weekDays(anchor);
    return {
      firstDay: days[0] ?? anchor,
      lastDay: days[DAYS_PER_WEEK - 1] ?? anchor,
    };
  }
  const date: Date = fromIsoDate(anchor);
  return {
    firstDay: toIsoDate(new Date(
      date.getFullYear(),
      date.getMonth(),
      1,
    )),
    lastDay: toIsoDate(new Date(
      date.getFullYear(),
      date.getMonth() + 1,
      0,
    )),
  };
}

/** The days to load for a calendar that can show any of its views at once: the week around the anchor, or its month. */
export function loadRange(view: CalendarView, anchor: string): DayRange {
  if (view === CalendarView.Month) {
    return visibleRange(CalendarView.Month, anchor);
  }
  return visibleRange(CalendarView.Week, anchor);
}

export function monthLead(anchor: string): number {
  const date: Date = fromIsoDate(anchor);
  return new Date(
    date.getFullYear(),
    date.getMonth(),
    1,
  ).getDay();
}

export function monthDays(anchor: string): string[] {
  const range: DayRange = visibleRange(CalendarView.Month, anchor);
  const count: number = fromIsoDate(range.lastDay).getDate();
  const first: Date = fromIsoDate(range.firstDay);
  return Array.from(
    { length: count },
    (_: unknown, index: number): string => toIsoDate(addDays(first, index)),
  );
}

/** One step of Previous or Next: a day, a week, or the first of the previous or next month. */
export function shiftAnchor(
  view: CalendarView,
  anchor: string,
  direction: -1 | 1,
): string {
  const date: Date = fromIsoDate(anchor);
  if (view === CalendarView.Month) {
    return toIsoDate(new Date(
      date.getFullYear(),
      date.getMonth() + direction,
      1,
    ));
  }
  return toIsoDate(addDays(date, direction * (view === CalendarView.Day ? 1 : DAYS_PER_WEEK)));
}

export function clampDay(
  day: string,
  firstDay: string,
  lastDay: string,
): string {
  if (day < firstDay) {
    return firstDay;
  }
  return day > lastDay ? lastDay : day;
}

/** "December 2026", "Nov 29 – Dec 5" or "Tue, Dec 1": what the title button shows. */
export function rangeLabel(view: CalendarView, anchor: string): string {
  if (view === CalendarView.Day) {
    return formatShortDate(fromIsoDate(anchor));
  }
  if (view === CalendarView.Month) {
    const date: Date = fromIsoDate(anchor);
    return `${date.toLocaleString('en-US', { month: 'long' })} ${date.getFullYear()}`;
  }
  const days: string[] = weekDays(anchor);
  const first: Date = fromIsoDate(days[0] ?? anchor);
  const last: Date = fromIsoDate(days[DAYS_PER_WEEK - 1] ?? anchor);
  const lastLabel: string = first.getMonth() === last.getMonth() ? String(last.getDate()) : formatMonthDay(last);
  return `${formatMonthDay(first)} – ${lastLabel}`;
}

/** The hours the grid covers: the earliest opening to the latest closing in the week, in whole hours. */
export function gridBounds(hours: readonly ShopOpeningHours[]): GridBounds {
  if (hours.length === 0) {
    return {
      start: DEFAULT_GRID_START,
      end: DEFAULT_GRID_END,
    };
  }
  const opens: number[] = hours.map((entry: ShopOpeningHours): number => fromTimeOfDay(entry.opens));
  const closes: number[] = hours.map((entry: ShopOpeningHours): number => fromTimeOfDay(entry.closes));
  return {
    start: Math.floor(Math.min(...opens) / MINUTES_PER_HOUR) * MINUTES_PER_HOUR,
    end: Math.ceil(Math.max(...closes) / MINUTES_PER_HOUR) * MINUTES_PER_HOUR,
  };
}

/** The opening hours of the weekday `day` falls on, or null on a closed day. */
export function hoursOn(day: string, hours: readonly ShopOpeningHours[]): ShopOpeningHours | null {
  const weekday: Weekday = WEEK_FROM_SUNDAY[fromIsoDate(day).getDay()] ?? Weekday.Sunday;
  return hours.find((entry: ShopOpeningHours): boolean => entry.day === weekday) ?? null;
}

/** Places each booking and open time of `day` on the shop's clock, whatever the browser's. */
export function toDaySummary(
  day: string,
  bookings: readonly AdminBookingDto[],
  openDays: readonly AvailableDay[],
  hours: readonly ShopOpeningHours[],
  timeZone: string,
): DaySummary {
  const placed: SlotBooking[] = bookings
    .filter((booking: AdminBookingDto): boolean => toIsoDateIn(timeZone, new Date(booking.startAt)) === day)
    .map((booking: AdminBookingDto): SlotBooking => ({
      booking,
      minutes: weekTimeIn(timeZone, new Date(booking.startAt)).minutes,
      durationMinutes: Math.round((Date.parse(booking.endAt) - Date.parse(booking.startAt)) / 60_000),
    }))
    .sort((left: SlotBooking, right: SlotBooking): number => left.minutes - right.minutes);
  const slotBookings: SlotBooking[] = placed.filter((slot: SlotBooking): boolean => !slot.booking.isTimeOff);
  const timeOff: SlotBooking[] = placed.filter((slot: SlotBooking): boolean => slot.booking.isTimeOff);
  const openSlots: OpenSlot[] = (openDays.find((open: AvailableDay): boolean => open.date === day)?.times ?? [])
    .map((startAt: string): OpenSlot => ({
      startAt,
      minutes: weekTimeIn(timeZone, new Date(startAt)).minutes,
    }))
    .sort((left: OpenSlot, right: OpenSlot): number => left.minutes - right.minutes);
  return {
    day,
    bookings: slotBookings,
    openSlots,
    timeOff: toTimeOffRuns(timeOff),
    hasHours: hoursOn(day, hours) !== null,
  };
}

/** The soonest open time on or after `fromDay` in the loaded days, as its day. */
export function nextOpenDay(openDays: readonly AvailableDay[], fromDay: string): string | null {
  return openDays
    .filter((open: AvailableDay): boolean => open.date >= fromDay && open.times.length > 0)
    .map((open: AvailableDay): string => open.date)
    .sort()[0] ?? null;
}

import {
  addDays,
  fromIsoDate,
  fromTimeOfDay,
  toIsoDate,
  toIsoDateIn,
  weekTimeIn,
} from '../../../../shared/utils/date.utils';
import { MAX_TIME_OFF_DAYS } from '../config/bookings-paths';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { TimeOffRequestDto } from '../dtos/time-off-request.dto';
import { SlotBooking } from '../models/slot-booking.model';
import { TimeOffRun } from '../models/time-off-run.model';

const MINUTES_PER_HOUR: number = 60;
const MINUTES_PER_DAY: number = 24 * MINUTES_PER_HOUR;
const MS_PER_DAY: number = 86_400_000;

/** Joins time-off bookings that touch into one run each, earliest first: the blocks the calendar draws. */
export function toTimeOffRuns(slots: readonly SlotBooking[]): TimeOffRun[] {
  const runs: TimeOffRun[] = [];
  for (const slot of [...slots].sort((left: SlotBooking, right: SlotBooking): number => left.minutes - right.minutes)) {
    const last: TimeOffRun | undefined = runs[runs.length - 1];
    if (last !== undefined && last.minutes + last.durationMinutes === slot.minutes) {
      last.bookingIds.push(slot.booking.id);
      last.durationMinutes += slot.durationMinutes;
    } else {
      runs.push({
        bookingIds: [slot.booking.id],
        minutes: slot.minutes,
        durationMinutes: slot.durationMinutes,
      });
    }
  }
  return runs;
}

/** `09:30:00`, the form the API reads a time of day in. */
export function toTimeOfDay(minutes: number): string {
  const hours: string = String(Math.floor(minutes / MINUTES_PER_HOUR)).padStart(2, '0');
  const rest: string = String(minutes % MINUTES_PER_HOUR).padStart(2, '0');
  return `${hours}:${rest}:00`;
}

/** The minutes from `first` to `last` in steps, both included. */
export function timeChoices(
  first: number,
  last: number,
  step: number,
): number[] {
  const choices: number[] = [];
  for (let minutes: number = first; minutes <= last; minutes += step) {
    choices.push(minutes);
  }
  return choices;
}

/** Whole days from `from` to `to`: 0 for the same day. */
export function daysBetween(from: string, to: string): number {
  return Math.round((fromIsoDate(to).getTime() - fromIsoDate(from).getTime()) / MS_PER_DAY);
}

/** `day` with the days right before and after it that also have time off, earliest first, at most one block's worth. */
export function toDaysOffInARow(
  day: string,
  hasTimeOff: (day: string) => boolean,
): string[] {
  const daysInARow: string[] = [day];
  for (const direction of [-1, 1]) {
    let neighbour: string = toIsoDate(addDays(fromIsoDate(day), direction));
    while (daysInARow.length < MAX_TIME_OFF_DAYS && hasTimeOff(neighbour)) {
      daysInARow.push(neighbour);
      neighbour = toIsoDate(addDays(fromIsoDate(neighbour), direction));
    }
  }
  return daysInARow.sort();
}

/**
 * The customers' bookings among `bookings` that overlap the time off and have not started, for the days the calendar
 * has loaded: what the form warns about before it is sent. The API checks every day itself and stays the judge.
 */
export function findBookingsInTheWay(
  bookings: readonly AdminBookingDto[],
  request: TimeOffRequestDto,
  timeZone: string,
): AdminBookingDto[] {
  const windowStart: number = request.startTime === null ? 0 : fromTimeOfDay(request.startTime);
  const windowEnd: number = request.endTime === null ? MINUTES_PER_DAY : fromTimeOfDay(request.endTime);
  return bookings.filter((booking: AdminBookingDto): boolean => {
    if (booking.isTimeOff || !booking.canChange) {
      return false;
    }

    const day: string = toIsoDateIn(timeZone, new Date(booking.startAt));
    const start: number = weekTimeIn(timeZone, new Date(booking.startAt)).minutes;
    const end: number = start + Math.round((Date.parse(booking.endAt) - Date.parse(booking.startAt)) / 60_000);
    const isInTheSpan: boolean = day >= request.from && day <= request.to;
    return isInTheSpan && start < windowEnd && windowStart < end;
  });
}

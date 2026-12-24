import { AvailableDay } from '../../../booking/dtos/available-day.dto';
import { Weekday } from '../../../../shared/models/weekday.model';
import { ShopOpeningHours } from '../../../shop/models/shop-opening-hours.model';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { CalendarView } from '../models/calendar-view.model';
import {
  clampDay,
  gridBounds,
  hoursOn,
  loadRange,
  monthDays,
  monthLead,
  nextOpenDay,
  rangeLabel,
  shiftAnchor,
  startOfWeek,
  toDaySummary,
  visibleRange,
  weekDays,
} from './calendar.utils';

const ZONE: string = 'Pacific/Honolulu';
const HOURS: ShopOpeningHours[] = [
  {
    day: Weekday.Tuesday,
    opens: '09:30:00',
    closes: '17:30:00',
  },
  {
    day: Weekday.Saturday,
    opens: '08:00:00',
    closes: '15:00:00',
  },
];

function booking(
  id: string,
  startAt: string,
  endAt: string,
): AdminBookingDto {
  return {
    id,
    startAt,
    endAt,
    canChange: true,
    customer: null,
    isTimeOff: false,
    note: null,
    isMadeOnThisSite: false,
  };
}

describe('calendar utils', (): void => {
  it('runs weeks from Sunday to Saturday', (): void => {
    expect(startOfWeek('2026-12-02')).toBe('2026-11-29');
    expect(weekDays('2026-12-02')).toEqual([
      '2026-11-29',
      '2026-11-30',
      '2026-12-01',
      '2026-12-02',
      '2026-12-03',
      '2026-12-04',
      '2026-12-05',
    ]);
  });

  it('reads the day, the week or the month in view, never more than 31 days', (): void => {
    expect(visibleRange(CalendarView.Day, '2026-12-02')).toEqual({
      firstDay: '2026-12-02',
      lastDay: '2026-12-02',
    });
    expect(visibleRange(CalendarView.Week, '2026-12-02')).toEqual({
      firstDay: '2026-11-29',
      lastDay: '2026-12-05',
    });
    expect(visibleRange(CalendarView.Month, '2026-12-02')).toEqual({
      firstDay: '2026-12-01',
      lastDay: '2026-12-31',
    });
  });

  it('loads the whole week for the day view, so its day strip has open counts', (): void => {
    expect(loadRange(CalendarView.Day, '2026-12-02')).toEqual(visibleRange(CalendarView.Week, '2026-12-02'));
  });

  it('lays a month out from its first weekday', (): void => {
    expect(monthLead('2026-12-15')).toBe(2);
    expect(monthDays('2026-02-10')).toHaveLength(28);
    expect(monthDays('2028-02-10')).toHaveLength(29);
  });

  it('steps a day, a week or a month at a time', (): void => {
    expect(shiftAnchor(
      CalendarView.Day,
      '2026-12-31',
      1,
    )).toBe('2027-01-01');
    expect(shiftAnchor(
      CalendarView.Week,
      '2026-12-02',
      -1,
    )).toBe('2026-11-25');
    expect(shiftAnchor(
      CalendarView.Month,
      '2026-12-15',
      1,
    )).toBe('2027-01-01');
  });

  it('keeps a day between the first and last the owner can reach', (): void => {
    expect(clampDay(
      '2026-11-01',
      '2026-12-01',
      '2027-01-30',
    )).toBe('2026-12-01');
    expect(clampDay(
      '2027-03-01',
      '2026-12-01',
      '2027-01-30',
    )).toBe('2027-01-30');
    expect(clampDay(
      '2026-12-10',
      '2026-12-01',
      '2027-01-30',
    )).toBe('2026-12-10');
  });

  it('labels a month, a week across two months and a day', (): void => {
    expect(rangeLabel(CalendarView.Month, '2026-12-15')).toBe('Dec 2026');
    expect(rangeLabel(CalendarView.Week, '2026-12-02')).toBe('11/29 – 12/5');
    expect(rangeLabel(CalendarView.Week, '2026-12-09')).toBe('12/6 – 12/12');
    expect(rangeLabel(CalendarView.Day, '2026-12-02')).toBe('Wed 12/2');
  });

  it('draws the grid from the earliest opening hour to the latest closing hour', (): void => {
    expect(gridBounds(HOURS)).toEqual({
      start: 480,
      end: 1080,
    });
    expect(gridBounds([])).toEqual({
      start: 480,
      end: 1080,
    });
  });

  it('finds the hours of a weekday, or none on a closed day', (): void => {
    expect(hoursOn('2026-12-01', HOURS)?.opens).toBe('09:30:00');
    expect(hoursOn('2026-12-02', HOURS)).toBeNull();
  });

  it('places bookings and open times on the shop clock, whatever the browser clock', (): void => {
    const openDays: AvailableDay[] = [
      {
        date: '2026-12-01',
        times: ['2026-12-01T21:30:00Z', '2026-12-01T20:00:00Z'],
      },
    ];
    const bookings: AdminBookingDto[] = [
      booking(
        'b2',
        '2026-12-01T22:00:00Z',
        '2026-12-01T22:45:00Z',
      ),
      booking(
        'b1',
        '2026-12-01T20:30:00Z',
        '2026-12-01T21:00:00Z',
      ),
      booking(
        'other-day',
        '2026-12-02T20:30:00Z',
        '2026-12-02T21:00:00Z',
      ),
    ];

    const summary: ReturnType<typeof toDaySummary> = toDaySummary(
      '2026-12-01',
      bookings,
      openDays,
      HOURS,
      ZONE,
    );

    expect(summary.bookings.map((slot: { booking: AdminBookingDto; }): string => slot.booking.id)).toEqual(['b1', 'b2']);
    expect(summary.bookings.map((slot: { minutes: number; }): number => slot.minutes)).toEqual([630, 720]);
    expect(summary.bookings.map((slot: { durationMinutes: number; }): number => slot.durationMinutes)).toEqual([30, 45]);
    expect(summary.openSlots.map((slot: { minutes: number; }): number => slot.minutes)).toEqual([600, 690]);
    expect(summary.hasHours).toBe(true);
  });

  it('keeps a time off out of the bookings and joins the ones that touch into one block', (): void => {
    const timeOff: AdminBookingDto[] = [
      {
        ...booking(
          't2',
          '2026-12-01T20:30:00Z',
          '2026-12-01T21:00:00Z',
        ),
        isTimeOff: true,
        note: null,
        isMadeOnThisSite: false,
      },
      {
        ...booking(
          't1',
          '2026-12-01T20:00:00Z',
          '2026-12-01T20:30:00Z',
        ),
        isTimeOff: true,
        note: null,
        isMadeOnThisSite: false,
      },
      {
        ...booking(
          't3',
          '2026-12-01T22:00:00Z',
          '2026-12-01T22:30:00Z',
        ),
        isTimeOff: true,
        note: null,
        isMadeOnThisSite: false,
      },
    ];

    const summary: ReturnType<typeof toDaySummary> = toDaySummary(
      '2026-12-01',
      timeOff,
      [],
      HOURS,
      ZONE,
    );

    expect(summary.bookings).toEqual([]);
    expect(summary.timeOff).toEqual([
      {
        bookingIds: ['t1', 't2'],
        minutes: 600,
        durationMinutes: 60,
      },
      {
        bookingIds: ['t3'],
        minutes: 720,
        durationMinutes: 30,
      },
    ]);
  });

  it('puts a late evening booking on the shop day it falls on, not the UTC day', (): void => {
    const late: AdminBookingDto = booking(
      'late',
      '2026-12-02T05:30:00Z',
      '2026-12-02T06:00:00Z',
    );

    expect(toDaySummary(
      '2026-12-01',
      [late],
      [],
      HOURS,
      ZONE,
    ).bookings).toHaveLength(1);
    expect(toDaySummary(
      '2026-12-02',
      [late],
      [],
      HOURS,
      ZONE,
    ).bookings).toHaveLength(0);
  });

  it('finds the first day with an open time', (): void => {
    const openDays: AvailableDay[] = [
      {
        date: '2026-12-03',
        times: [],
      },
      {
        date: '2026-12-05',
        times: ['2026-12-05T20:00:00Z'],
      },
    ];

    expect(nextOpenDay(openDays, '2026-12-01')).toBe('2026-12-05');
    expect(nextOpenDay(openDays, '2026-12-06')).toBeNull();
  });
});

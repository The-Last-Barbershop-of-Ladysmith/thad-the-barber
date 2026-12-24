import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { TimeOffRequestDto } from '../dtos/time-off-request.dto';
import { SlotBooking } from '../models/slot-booking.model';
import {
  daysBetween,
  findBookingsInTheWay,
  timeChoices,
  toDaysOffInARow,
  toTimeOfDay,
  toTimeOffRuns,
} from './time-off.utils';

const ZONE: string = 'Pacific/Honolulu';

function slot(
  id: string,
  minutes: number,
  durationMinutes: number,
): SlotBooking {
  return {
    booking: {
      id,
      startAt: '2026-12-01T20:00:00Z',
      endAt: '2026-12-01T20:30:00Z',
      canChange: true,
      customer: null,
      isTimeOff: true,
      note: null,
      isMadeOnThisSite: false,
    },
    minutes,
    durationMinutes,
  };
}

function booking(
  id: string,
  startAt: string,
  endAt: string,
  isTimeOff: boolean = false,
): AdminBookingDto {
  return {
    id,
    startAt,
    endAt,
    canChange: true,
    customer: null,
    isTimeOff,
    note: null,
    isMadeOnThisSite: false,
  };
}

function request(startTime: string | null, endTime: string | null): TimeOffRequestDto {
  return {
    from: '2026-12-01',
    to: '2026-12-02',
    startTime,
    endTime,
  };
}

describe('time off utils', (): void => {
  it('joins time-off bookings that touch, whatever order they come in, and leaves a gap alone', (): void => {
    expect(toTimeOffRuns([
      slot(
        'c',
        720,
        30,
      ),
      slot(
        'b',
        630,
        30,
      ),
      slot(
        'a',
        600,
        30,
      ),
    ])).toEqual([
      {
        bookingIds: ['a', 'b'],
        minutes: 600,
        durationMinutes: 60,
      },
      {
        bookingIds: ['c'],
        minutes: 720,
        durationMinutes: 30,
      },
    ]);
  });

  it('has no runs for no bookings', (): void => {
    expect(toTimeOffRuns([])).toEqual([]);
  });

  it.each([
    [0, '00:00:00'],
    [570, '09:30:00'],
    [1_005, '16:45:00'],
  ])('writes minute %i as %s', (minutes: number, expected: string): void => {
    expect(toTimeOfDay(minutes)).toBe(expected);
  });

  it('lists the choices in steps, both ends included', (): void => {
    expect(timeChoices(
      540,
      600,
      15,
    )).toEqual([
      540,
      555,
      570,
      585,
      600,
    ]);
    expect(timeChoices(
      600,
      540,
      15,
    )).toEqual([]);
  });

  it('counts whole days between two days, across a month end', (): void => {
    expect(daysBetween('2026-12-01', '2026-12-01')).toBe(0);
    expect(daysBetween('2026-11-30', '2026-12-31')).toBe(31);
  });

  describe('findBookingsInTheWay', (): void => {
    const morning: AdminBookingDto = booking(
      'morning',
      '2026-12-01T19:30:00Z',
      '2026-12-01T20:00:00Z',
    );

    it('finds a customer booking inside whole days', (): void => {
      expect(findBookingsInTheWay(
        [morning],
        request(null, null),
        ZONE,
      )).toEqual([morning]);
    });

    it('ignores a booking that has already started', (): void => {
      const started: AdminBookingDto = {
        ...morning,
        canChange: false,
      };

      expect(findBookingsInTheWay(
        [started],
        request(null, null),
        ZONE,
      )).toEqual([]);
    });

    it('ignores a time off, a day outside the span and a booking after the part of the day', (): void => {
      const timeOff: AdminBookingDto = booking(
        'off',
        '2026-12-01T19:30:00Z',
        '2026-12-01T20:00:00Z',
        true,
      );
      const otherDay: AdminBookingDto = booking(
        'later',
        '2026-12-05T19:30:00Z',
        '2026-12-05T20:00:00Z',
      );

      expect(findBookingsInTheWay(
        [
          timeOff,
          otherDay,
          morning,
        ],
        request('08:00:00', '09:00:00'),
        ZONE,
      )).toEqual([]);
    });

    it('does not count a booking that ends exactly where the span starts', (): void => {
      expect(findBookingsInTheWay(
        [morning],
        request('10:00:00', '12:00:00'),
        ZONE,
      )).toEqual([]);
      expect(findBookingsInTheWay(
        [morning],
        request('09:59:00', '12:00:00'),
        ZONE,
      )).toEqual([morning]);
    });
  });
});

describe(
  'toDaysOffInARow',
  (): void => {
    const off: Set<string> = new Set<string>([
      '2026-12-30',
      '2026-12-31',
      '2027-01-01',
      '2027-01-02',
      '2027-01-05',
    ]);
    const hasTimeOff: (day: string) => boolean = (day: string): boolean => off.has(day);

    it(
      'runs across a month and year end, both ways from any day in the run',
      (): void => {
        const expected: string[] = [
          '2026-12-30',
          '2026-12-31',
          '2027-01-01',
          '2027-01-02',
        ];
        expect(toDaysOffInARow('2026-12-31', hasTimeOff)).toEqual(expected);
        expect(toDaysOffInARow('2026-12-30', hasTimeOff)).toEqual(expected);
        expect(toDaysOffInARow('2027-01-02', hasTimeOff)).toEqual(expected);
      },
    );

    it(
      'stops at a day with no time off and is only the day when its neighbours have none',
      (): void => {
        expect(toDaysOffInARow('2027-01-05', hasTimeOff)).toEqual(['2027-01-05']);
      },
    );

    it(
      'stops at the longest block the API takes',
      (): void => {
        expect(toDaysOffInARow('2026-12-01', (): boolean => true)).toHaveLength(31);
      },
    );
  },
);

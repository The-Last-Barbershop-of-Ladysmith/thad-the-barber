import { RequestStatus } from '../../../../shared/models/request.models';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { AdminBookingsError } from '../models/admin-bookings-error.model';
import { TimeOffOutcomeKind } from '../models/time-off-outcome-kind.model';
import * as AdminBookingsActions from './admin-bookings.actions';
import { adminBookingsReducer } from './admin-bookings.reducer';
import { AdminBookingsState, initialAdminBookingsState } from './admin-bookings.state';

const BOOKING: AdminBookingDto = {
  id: 'bk_1',
  startAt: '2026-12-02T20:00:00Z',
  endAt: '2026-12-02T20:30:00Z',
  canChange: true,
  customer: {
    id: 'C1',
    name: 'Chris Alvarez',
    phone: '+15550100142',
  },
  isTimeOff: false,
  note: null,
  isMadeOnThisSite: false,
};

const LOADED: AdminBookingsState = {
  ...initialAdminBookingsState,
  openDays: [
    {
      date: '2026-12-02',
      times: ['2026-12-02T20:00:00Z', '2026-12-02T20:30:00Z'],
    },
  ],
};

describe('adminBookingsReducer', (): void => {
  it('remembers the days it was asked for, and keeps what it shows while it loads them again', (): void => {
    const loaded: AdminBookingsState = adminBookingsReducer(
      {
        ...LOADED,
        bookings: [BOOKING],
      },
      AdminBookingsActions.AdminBookingsRequest({
        dayRange: {
          firstDay: '2026-12-01',
          lastDay: '2026-12-31',
        },
      }),
    );

    expect(loaded.loadStatus).toBe(RequestStatus.Pending);
    expect(loaded.dayRange?.lastDay).toBe('2026-12-31');
    expect(loaded.bookings).toEqual([BOOKING]);
  });

  it('takes a time off the open days when it was just taken, and says why', (): void => {
    const refused: AdminBookingsState = adminBookingsReducer(
      LOADED,
      AdminBookingsActions.AdminBookingCreateFailure({
        error: AdminBookingsError.SlotTaken,
        takenStartAt: '2026-12-02T20:00:00Z',
      }),
    );

    expect(refused.submitStatus).toBe(RequestStatus.Error);
    expect(refused.submitError).toBe(AdminBookingsError.SlotTaken);
    expect(refused.openDays[0]?.times).toEqual(['2026-12-02T20:30:00Z']);
  });

  it('leaves the open days alone when Square did not answer', (): void => {
    const refused: AdminBookingsState = adminBookingsReducer(
      LOADED,
      AdminBookingsActions.AdminBookingMoveFailure({
        error: AdminBookingsError.Down,
        takenStartAt: null,
      }),
    );

    expect(refused.openDays).toEqual(LOADED.openDays);
  });

  it('keeps the booking just made for the sheet, and a move or cancel as an outcome', (): void => {
    const booked: AdminBookingsState = adminBookingsReducer(
      LOADED,
      AdminBookingsActions.AdminBookingCreateSuccess({ booking: BOOKING }),
    );
    const cancelled: AdminBookingsState = adminBookingsReducer(
      LOADED,
      AdminBookingsActions.AdminBookingCancelSuccess({ booking: BOOKING }),
    );

    expect(booked.booked).toEqual(BOOKING);
    expect(cancelled.outcome).toEqual({
      kind: 'cancelled',
      name: 'Chris Alvarez',
      startAt: BOOKING.startAt,
    });
  });

  it('clears the last attempt without touching the calendar', (): void => {
    const cleared: AdminBookingsState = adminBookingsReducer(
      {
        ...LOADED,
        submitError: AdminBookingsError.Down,
        booked: BOOKING,
      },
      AdminBookingsActions.AdminBookingsSubmitReset(),
    );

    expect(cleared.submitError).toBeNull();
    expect(cleared.booked).toBeNull();
    expect(cleared.openDays).toEqual(LOADED.openDays);
  });

  it('clears the conflicts of an earlier time off when a new one is sent', (): void => {
    const sending: AdminBookingsState = adminBookingsReducer(
      {
        ...LOADED,
        timeOffConflicts: [BOOKING],
      },
      AdminBookingsActions.AdminTimeOffBlock({
        request: {
          from: '2026-12-02',
          to: '2026-12-02',
          startTime: null,
          endTime: null,
        },
      }),
    );

    expect(sending.submitStatus).toBe(RequestStatus.Pending);
    expect(sending.timeOffConflicts).toEqual([]);
  });

  it('says how many times were blocked', (): void => {
    const blocked: AdminBookingsState = adminBookingsReducer(
      LOADED,
      AdminBookingsActions.AdminTimeOffBlockSuccess({
        blocked: [
          {
            ...BOOKING,
            isTimeOff: true,
            note: null,
            isMadeOnThisSite: false,
            customer: null,
          },
          {
            ...BOOKING,
            id: 'bk_2',
            isTimeOff: true,
            note: null,
            isMadeOnThisSite: false,
            customer: null,
          },
        ],
      }),
    );

    expect(blocked.submitStatus).toBe(RequestStatus.Success);
    expect(blocked.timeOffOutcome).toEqual({
      kind: TimeOffOutcomeKind.Blocked,
      count: 2,
    });
  });

  it('keeps the bookings that stopped a time off, and why', (): void => {
    const refused: AdminBookingsState = adminBookingsReducer(
      LOADED,
      AdminBookingsActions.AdminTimeOffBlockFailure({
        error: AdminBookingsError.TimeOffConflict,
        conflicts: [BOOKING],
      }),
    );

    expect(refused.submitStatus).toBe(RequestStatus.Error);
    expect(refused.submitError).toBe(AdminBookingsError.TimeOffConflict);
    expect(refused.timeOffConflicts).toEqual([BOOKING]);
    expect(refused.takenStartAt).toBeNull();
  });

  it('says how many blocked times were opened again', (): void => {
    const opened: AdminBookingsState = adminBookingsReducer(
      LOADED,
      AdminBookingsActions.AdminTimeOffUnblockSuccess({ count: 3 }),
    );

    expect(opened.timeOffOutcome).toEqual({
      kind: TimeOffOutcomeKind.Unblocked,
      count: 3,
    });
  });

  it('forgets a time off outcome and its conflicts on reset', (): void => {
    const reset: AdminBookingsState = adminBookingsReducer(
      {
        ...LOADED,
        timeOffConflicts: [BOOKING],
        timeOffOutcome: {
          kind: TimeOffOutcomeKind.Blocked,
          count: 1,
        },
      },
      AdminBookingsActions.AdminBookingsSubmitReset(),
    );

    expect(reset.timeOffConflicts).toEqual([]);
    expect(reset.timeOffOutcome).toBeNull();
  });
});

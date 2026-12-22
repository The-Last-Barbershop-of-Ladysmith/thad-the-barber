import { ActionReducer, createReducer, on } from '@ngrx/store';
import { RequestStatus } from '../../../../shared/models/request.models';
import { AvailableDay } from '../../../booking/dtos/available-day.dto';
import { DayRange } from '../../../booking/models/day-range.model';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { AdminBookingsError } from '../models/admin-bookings-error.model';
import { TimeOffOutcomeKind } from '../models/time-off-outcome-kind.model';
import * as AdminBookingsActions from './admin-bookings.actions';
import { AdminBookingsState, initialAdminBookingsState } from './admin-bookings.state';

function withoutTime(openDays: AvailableDay[], startAt: string | null): AvailableDay[] {
  if (startAt === null) {
    return openDays;
  }
  return openDays.map((day: AvailableDay): AvailableDay => ({
    ...day,
    times: day.times.filter((time: string): boolean => Date.parse(time) !== Date.parse(startAt)),
  }));
}

function submitting(state: AdminBookingsState): AdminBookingsState {
  return {
    ...state,
    submitStatus: RequestStatus.Pending,
    submitError: null,
    takenStartAt: null,
  };
}

function refused(
  state: AdminBookingsState,
  error: AdminBookingsError,
  takenStartAt: string | null,
): AdminBookingsState {
  return {
    ...state,
    submitStatus: RequestStatus.Error,
    submitError: error,
    takenStartAt,
    openDays: withoutTime(state.openDays, takenStartAt),
  };
}

export const adminBookingsReducer: ActionReducer<AdminBookingsState> = createReducer(
  initialAdminBookingsState,
  on(
    AdminBookingsActions.AdminBookingsRequest,
    (state: AdminBookingsState, { dayRange }: { dayRange: DayRange; }): AdminBookingsState => ({
      ...state,
      dayRange,
      loadStatus: RequestStatus.Pending,
      loadError: null,
    }),
  ),
  on(
    AdminBookingsActions.AdminBookingsRequestSuccess,
    (
      state: AdminBookingsState,
      { bookings, openDays }: { bookings: AdminBookingDto[]; openDays: AvailableDay[]; },
    ): AdminBookingsState => ({
      ...state,
      bookings,
      openDays,
      loadStatus: RequestStatus.Success,
    }),
  ),
  on(
    AdminBookingsActions.AdminBookingsRequestFailure,
    (state: AdminBookingsState, { error }: { error: AdminBookingsError; }): AdminBookingsState => ({
      ...state,
      loadStatus: RequestStatus.Error,
      loadError: error,
    }),
  ),
  on(AdminBookingsActions.AdminBookingCreate, submitting),
  on(AdminBookingsActions.AdminBookingMove, submitting),
  on(AdminBookingsActions.AdminBookingCancel, submitting),
  on(
    AdminBookingsActions.AdminBookingCreateSuccess,
    (state: AdminBookingsState, { booking }: { booking: AdminBookingDto; }): AdminBookingsState => ({
      ...state,
      submitStatus: RequestStatus.Success,
      booked: booking,
    }),
  ),
  on(
    AdminBookingsActions.AdminBookingMoveSuccess,
    (state: AdminBookingsState, { booking }: { booking: AdminBookingDto; }): AdminBookingsState => ({
      ...state,
      submitStatus: RequestStatus.Success,
      outcome: {
        kind: 'moved',
        name: booking.customer?.name ?? '',
        startAt: booking.startAt,
      },
    }),
  ),
  on(
    AdminBookingsActions.AdminBookingCancelSuccess,
    (state: AdminBookingsState, { booking }: { booking: AdminBookingDto; }): AdminBookingsState => ({
      ...state,
      submitStatus: RequestStatus.Success,
      outcome: {
        kind: 'cancelled',
        name: booking.customer?.name ?? '',
        startAt: booking.startAt,
      },
    }),
  ),
  on(
    AdminBookingsActions.AdminBookingCreateFailure,
    AdminBookingsActions.AdminBookingMoveFailure,
    (
      state: AdminBookingsState,
      { error, takenStartAt }: { error: AdminBookingsError; takenStartAt: string | null; },
    ): AdminBookingsState => refused(
      state,
      error,
      takenStartAt,
    ),
  ),
  on(
    AdminBookingsActions.AdminBookingCancelFailure,
    (state: AdminBookingsState, { error }: { error: AdminBookingsError; }): AdminBookingsState =>
      refused(
        state,
        error,
        null,
      ),
  ),
  on(
    AdminBookingsActions.AdminTimeOffBlock,
    (state: AdminBookingsState): AdminBookingsState => ({
      ...submitting(state),
      timeOffConflicts: [],
    }),
  ),
  on(
    AdminBookingsActions.AdminTimeOffBlockSuccess,
    (state: AdminBookingsState, { blocked }: { blocked: AdminBookingDto[]; }): AdminBookingsState => ({
      ...state,
      submitStatus: RequestStatus.Success,
      timeOffOutcome: {
        kind: TimeOffOutcomeKind.Blocked,
        count: blocked.length,
      },
    }),
  ),
  on(
    AdminBookingsActions.AdminTimeOffBlockFailure,
    (
      state: AdminBookingsState,
      { error, conflicts }: { error: AdminBookingsError; conflicts: AdminBookingDto[]; },
    ): AdminBookingsState => ({
      ...refused(
        state,
        error,
        null,
      ),
      timeOffConflicts: conflicts,
    }),
  ),
  on(AdminBookingsActions.AdminTimeOffUnblock, submitting),
  on(
    AdminBookingsActions.AdminTimeOffUnblockSuccess,
    (state: AdminBookingsState, { count }: { count: number; }): AdminBookingsState => ({
      ...state,
      submitStatus: RequestStatus.Success,
      timeOffOutcome: {
        kind: TimeOffOutcomeKind.Unblocked,
        count,
      },
    }),
  ),
  on(
    AdminBookingsActions.AdminTimeOffUnblockFailure,
    (state: AdminBookingsState, { error }: { error: AdminBookingsError; }): AdminBookingsState =>
      refused(
        state,
        error,
        null,
      ),
  ),
  on(
    AdminBookingsActions.AdminBookingsSubmitReset,
    (state: AdminBookingsState): AdminBookingsState => ({
      ...state,
      submitStatus: RequestStatus.Idle,
      submitError: null,
      takenStartAt: null,
      booked: null,
      outcome: null,
      timeOffConflicts: [],
      timeOffOutcome: null,
    }),
  ),
);

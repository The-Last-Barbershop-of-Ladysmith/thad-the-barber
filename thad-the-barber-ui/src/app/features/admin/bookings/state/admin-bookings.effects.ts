import { inject } from '@angular/core';
import { Actions, FunctionalEffect, createEffect, ofType } from '@ngrx/effects';
import { Action, Store } from '@ngrx/store';
import {
  EMPTY,
  Observable,
  catchError,
  forkJoin,
  map,
  mergeMap,
  of,
  retry,
  switchMap,
  throwError,
  timer,
  withLatestFrom,
} from 'rxjs';
import { ProblemCode } from '../../../../shared/models/problem-code.model';
import { getProblemCode } from '../../../../shared/utils/problem.utils';
import { AppState } from '../../../../store/app.state';
import { AvailableDay } from '../../../booking/dtos/available-day.dto';
import { DayRange } from '../../../booking/models/day-range.model';
import { AvailabilityService } from '../../../booking/services/availability.service';
import { AdminBookingRequestDto } from '../dtos/admin-booking-request.dto';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { TimeOffRequestDto } from '../dtos/time-off-request.dto';
import { AdminBookingsError } from '../models/admin-bookings-error.model';
import { AdminBookingsService } from '../services/admin-bookings.service';
import { toAdminBookingsError, toTimeOffConflicts } from '../utils/bookings-error.utils';
import * as AdminBookingsActions from './admin-bookings.actions';
import { adminBookingsFeature } from './admin-bookings.feature';

/** Square can answer late right after hundreds of changes, as when a month of time off is opened again; a read it didn't answer is tried once more. */
const READ_RETRY_DELAY_MS: number = 1500;

function retryWhenSquareIsDown(error: unknown): Observable<number> {
  if (toAdminBookingsError(error) === AdminBookingsError.Down) {
    return timer(READ_RETRY_DELAY_MS);
  }
  return throwError((): unknown => error);
}

/** A range wholly outside the booking window has no open times; the bookings in it still show. */
function loadOpenDays(availability: AvailabilityService, dayRange: DayRange): Observable<AvailableDay[]> {
  return availability.getAvailableDays(dayRange).pipe(
    catchError((error: unknown): Observable<AvailableDay[]> => {
      if (getProblemCode(error) === ProblemCode.OutsideBookingWindow) {
        return of([]);
      }
      return throwError((): unknown => error);
    }),
  );
}

function takenTime(error: unknown, startAt: string): string | null {
  return toAdminBookingsError(error) === AdminBookingsError.SlotTaken ? startAt : null;
}

export const loadAdminBookings: FunctionalEffect = createEffect(
  (
    actions$: Actions = inject<Actions>(Actions),
    service: AdminBookingsService = inject(AdminBookingsService),
    availability: AvailabilityService = inject(AvailabilityService),
  ): Observable<Action> =>
    actions$.pipe(
      ofType(AdminBookingsActions.AdminBookingsRequest),
      switchMap(({ dayRange }: { dayRange: DayRange; }): Observable<Action> =>
        forkJoin({
          bookings: service.list(dayRange),
          openDays: loadOpenDays(availability, dayRange),
        }).pipe(
          retry({ count: 1, delay: retryWhenSquareIsDown }),
          map(({ bookings, openDays }: { bookings: AdminBookingDto[]; openDays: AvailableDay[]; }): Action =>
            AdminBookingsActions.AdminBookingsRequestSuccess({ bookings, openDays })),
          catchError((error: unknown): Observable<Action> =>
            of(AdminBookingsActions.AdminBookingsRequestFailure({ error: toAdminBookingsError(error) }))),
        )),
    ),
  { functional: true },
);

export const createAdminBooking: FunctionalEffect = createEffect(
  (
    actions$: Actions = inject<Actions>(Actions),
    service: AdminBookingsService = inject(AdminBookingsService),
  ): Observable<Action> =>
    actions$.pipe(
      ofType(AdminBookingsActions.AdminBookingCreate),
      switchMap(({ request }: { request: AdminBookingRequestDto; }): Observable<Action> =>
        service.create(request).pipe(
          map((booking: AdminBookingDto): Action => AdminBookingsActions.AdminBookingCreateSuccess({ booking })),
          catchError((error: unknown): Observable<Action> =>
            of(AdminBookingsActions.AdminBookingCreateFailure({
              error: toAdminBookingsError(error),
              takenStartAt: takenTime(error, request.startAt),
            }))),
        )),
    ),
  { functional: true },
);

export const moveAdminBooking: FunctionalEffect = createEffect(
  (
    actions$: Actions = inject<Actions>(Actions),
    service: AdminBookingsService = inject(AdminBookingsService),
  ): Observable<Action> =>
    actions$.pipe(
      ofType(AdminBookingsActions.AdminBookingMove),
      switchMap(({ id, startAt }: { id: string; startAt: string; }): Observable<Action> =>
        service.move(id, startAt).pipe(
          map((booking: AdminBookingDto): Action => AdminBookingsActions.AdminBookingMoveSuccess({ booking })),
          catchError((error: unknown): Observable<Action> =>
            of(AdminBookingsActions.AdminBookingMoveFailure({
              error: toAdminBookingsError(error),
              takenStartAt: takenTime(error, startAt),
            }))),
        )),
    ),
  { functional: true },
);

export const cancelAdminBooking: FunctionalEffect = createEffect(
  (
    actions$: Actions = inject<Actions>(Actions),
    service: AdminBookingsService = inject(AdminBookingsService),
  ): Observable<Action> =>
    actions$.pipe(
      ofType(AdminBookingsActions.AdminBookingCancel),
      switchMap(({ booking }: { booking: AdminBookingDto; }): Observable<Action> =>
        service.cancel(booking.id).pipe(
          map((): Action => AdminBookingsActions.AdminBookingCancelSuccess({ booking })),
          catchError((error: unknown): Observable<Action> =>
            of(AdminBookingsActions.AdminBookingCancelFailure({ error: toAdminBookingsError(error) }))),
        )),
    ),
  { functional: true },
);

export const blockAdminTimeOff: FunctionalEffect = createEffect(
  (
    actions$: Actions = inject<Actions>(Actions),
    service: AdminBookingsService = inject(AdminBookingsService),
  ): Observable<Action> =>
    actions$.pipe(
      ofType(AdminBookingsActions.AdminTimeOffBlock),
      switchMap(({ request }: { request: TimeOffRequestDto; }): Observable<Action> =>
        service.block(request).pipe(
          map((blocked: AdminBookingDto[]): Action => AdminBookingsActions.AdminTimeOffBlockSuccess({ blocked })),
          catchError((error: unknown): Observable<Action> =>
            of(AdminBookingsActions.AdminTimeOffBlockFailure({
              error: toAdminBookingsError(error),
              conflicts: toTimeOffConflicts(error),
            }))),
        )),
    ),
  { functional: true },
);

export const unblockAdminTimeOff: FunctionalEffect = createEffect(
  (
    actions$: Actions = inject<Actions>(Actions),
    service: AdminBookingsService = inject(AdminBookingsService),
  ): Observable<Action> =>
    actions$.pipe(
      ofType(AdminBookingsActions.AdminTimeOffUnblock),
      switchMap(({ bookingIds }: { bookingIds: string[]; }): Observable<Action> =>
        service.unblock({ bookingIds }).pipe(
          map((): Action => AdminBookingsActions.AdminTimeOffUnblockSuccess({ count: bookingIds.length })),
          catchError((error: unknown): Observable<Action> =>
            of(AdminBookingsActions.AdminTimeOffUnblockFailure({ error: toAdminBookingsError(error) }))),
        )),
    ),
  { functional: true },
);

/** After a booking, a move or a cancel the same days are read again, so the calendar shows what Square now holds. */
export const reloadAfterChange: FunctionalEffect = createEffect(
  (
    actions$: Actions = inject<Actions>(Actions),
    store: Store<AppState> = inject<Store<AppState>>(Store),
  ): Observable<Action> =>
    actions$.pipe(
      ofType(
        AdminBookingsActions.AdminBookingCreateSuccess,
        AdminBookingsActions.AdminBookingMoveSuccess,
        AdminBookingsActions.AdminBookingCancelSuccess,
        AdminBookingsActions.AdminTimeOffBlockSuccess,
        AdminBookingsActions.AdminTimeOffBlockFailure,
        AdminBookingsActions.AdminTimeOffUnblockSuccess,
      ),

      withLatestFrom(store.select(adminBookingsFeature.selectDayRange)),
      // eslint-disable-next-line @typescript-eslint/no-unsafe-enum-assignment -- ofType over several actions types the stream by the action type enum.
      mergeMap(([, dayRange]: [Action, DayRange | null]): Observable<Action> => {
        if (dayRange === null) {
          return EMPTY;
        }
        return of(AdminBookingsActions.AdminBookingsRequest({ dayRange }));
      }),
    ),
  { functional: true },
);

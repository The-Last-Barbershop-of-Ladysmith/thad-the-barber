import { createAction, props } from '@ngrx/store';
import { AvailableDay } from '../../../booking/dtos/available-day.dto';
import { DayRange } from '../../../booking/models/day-range.model';
import { AdminBookingRequestDto } from '../dtos/admin-booking-request.dto';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { TimeOffRequestDto } from '../dtos/time-off-request.dto';
import { AdminBookingsError } from '../models/admin-bookings-error.model';

export enum AdminBookingsActionTypes {
  AdminBookingsRequest = '[Admin Bookings] Requested',
  AdminBookingsRequestSuccess = '[Admin Bookings API] Request Success',
  AdminBookingsRequestFailure = '[Admin Bookings API] Request Failed',
  AdminBookingCreate = '[Admin Bookings] Booking Requested',
  AdminBookingCreateSuccess = '[Admin Bookings API] Booking Success',
  AdminBookingCreateFailure = '[Admin Bookings API] Booking Failed',
  AdminBookingMove = '[Admin Bookings] Move Requested',
  AdminBookingMoveSuccess = '[Admin Bookings API] Move Success',
  AdminBookingMoveFailure = '[Admin Bookings API] Move Failed',
  AdminBookingCancel = '[Admin Bookings] Cancel Requested',
  AdminBookingCancelSuccess = '[Admin Bookings API] Cancel Success',
  AdminBookingCancelFailure = '[Admin Bookings API] Cancel Failed',
  AdminTimeOffBlock = '[Admin Bookings] Time Off Block Requested',
  AdminTimeOffBlockSuccess = '[Admin Bookings API] Time Off Block Success',
  AdminTimeOffBlockFailure = '[Admin Bookings API] Time Off Block Failed',
  AdminTimeOffUnblock = '[Admin Bookings] Time Off Unblock Requested',
  AdminTimeOffUnblockSuccess = '[Admin Bookings API] Time Off Unblock Success',
  AdminTimeOffUnblockFailure = '[Admin Bookings API] Time Off Unblock Failed',
  AdminBookingsSubmitReset = '[Admin Bookings] Submit Reset',
}

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingsRequest = createAction(
  AdminBookingsActionTypes.AdminBookingsRequest,
  props<{ dayRange: DayRange; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingsRequestSuccess = createAction(
  AdminBookingsActionTypes.AdminBookingsRequestSuccess,
  props<{ bookings: AdminBookingDto[]; openDays: AvailableDay[]; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingsRequestFailure = createAction(
  AdminBookingsActionTypes.AdminBookingsRequestFailure,
  props<{ error: AdminBookingsError; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingCreate = createAction(
  AdminBookingsActionTypes.AdminBookingCreate,
  props<{ request: AdminBookingRequestDto; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingCreateSuccess = createAction(
  AdminBookingsActionTypes.AdminBookingCreateSuccess,
  props<{ booking: AdminBookingDto; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingCreateFailure = createAction(
  AdminBookingsActionTypes.AdminBookingCreateFailure,
  props<{ error: AdminBookingsError; takenStartAt: string | null; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingMove = createAction(
  AdminBookingsActionTypes.AdminBookingMove,
  props<{ id: string; startAt: string; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingMoveSuccess = createAction(
  AdminBookingsActionTypes.AdminBookingMoveSuccess,
  props<{ booking: AdminBookingDto; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingMoveFailure = createAction(
  AdminBookingsActionTypes.AdminBookingMoveFailure,
  props<{ error: AdminBookingsError; takenStartAt: string | null; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingCancel = createAction(
  AdminBookingsActionTypes.AdminBookingCancel,
  props<{ booking: AdminBookingDto; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingCancelSuccess = createAction(
  AdminBookingsActionTypes.AdminBookingCancelSuccess,
  props<{ booking: AdminBookingDto; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingCancelFailure = createAction(
  AdminBookingsActionTypes.AdminBookingCancelFailure,
  props<{ error: AdminBookingsError; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminTimeOffBlock = createAction(
  AdminBookingsActionTypes.AdminTimeOffBlock,
  props<{ request: TimeOffRequestDto; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminTimeOffBlockSuccess = createAction(
  AdminBookingsActionTypes.AdminTimeOffBlockSuccess,
  props<{ blocked: AdminBookingDto[]; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminTimeOffBlockFailure = createAction(
  AdminBookingsActionTypes.AdminTimeOffBlockFailure,
  props<{ error: AdminBookingsError; conflicts: AdminBookingDto[]; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminTimeOffUnblock = createAction(
  AdminBookingsActionTypes.AdminTimeOffUnblock,
  props<{ bookingIds: string[]; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminTimeOffUnblockSuccess = createAction(
  AdminBookingsActionTypes.AdminTimeOffUnblockSuccess,
  props<{ count: number; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminTimeOffUnblockFailure = createAction(
  AdminBookingsActionTypes.AdminTimeOffUnblockFailure,
  props<{ error: AdminBookingsError; }>(),
);

// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the ActionCreator type.
export const AdminBookingsSubmitReset = createAction(
  AdminBookingsActionTypes.AdminBookingsSubmitReset,
);

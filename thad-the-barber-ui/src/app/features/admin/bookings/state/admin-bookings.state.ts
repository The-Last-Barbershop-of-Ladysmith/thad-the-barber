import { RequestStatus } from '../../../../shared/models/request.models';
import { AvailableDay } from '../../../booking/dtos/available-day.dto';
import { DayRange } from '../../../booking/models/day-range.model';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { AdminBookingsError } from '../models/admin-bookings-error.model';
import { BookingOutcome } from '../models/booking-outcome.model';
import { TimeOffOutcome } from '../models/time-off-outcome.model';

export interface AdminBookingsState {
  /** The days the lists below were asked for; a change reloads the same days. */
  dayRange: DayRange | null;
  bookings: AdminBookingDto[];
  openDays: AvailableDay[];
  loadStatus: RequestStatus;
  loadError: AdminBookingsError | null;
  /** Booking, moving and cancelling share one status: only one is sent at a time. */
  submitStatus: RequestStatus;
  submitError: AdminBookingsError | null;
  /** The time a refused booking or move asked for, which is taken. */
  takenStartAt: string | null;
  /** The booking just made, so the sheet can say who and when. */
  booked: AdminBookingDto | null;
  outcome: BookingOutcome | null;
  /** The customers' bookings that stopped a time off, as the API listed them. */
  timeOffConflicts: AdminBookingDto[];
  timeOffOutcome: TimeOffOutcome | null;
}

export const initialAdminBookingsState: AdminBookingsState = {
  dayRange: null,
  bookings: [],
  openDays: [],
  loadStatus: RequestStatus.Idle,
  loadError: null,
  submitStatus: RequestStatus.Idle,
  submitError: null,
  takenStartAt: null,
  booked: null,
  outcome: null,
  timeOffConflicts: [],
  timeOffOutcome: null,
};

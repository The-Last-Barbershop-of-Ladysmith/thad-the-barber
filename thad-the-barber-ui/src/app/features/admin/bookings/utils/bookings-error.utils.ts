import { HttpErrorResponse } from '@angular/common/http';
import { ProblemCode } from '../../../../shared/models/problem-code.model';
import { getProblemCode } from '../../../../shared/utils/problem.utils';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { AdminBookingsError } from '../models/admin-bookings-error.model';

/** What the calendar says for a failed call, by the API's problem `code`. */
export function toAdminBookingsError(error: unknown): AdminBookingsError {
  switch (getProblemCode(error)) {
    case ProblemCode.SlotUnavailable:
      return AdminBookingsError.SlotTaken;
    case ProblemCode.BookingStarted:
    case ProblemCode.BookingCancelled:
    case ProblemCode.BookingNotFound:
      return AdminBookingsError.NotChangeable;
    case ProblemCode.TimeOffConflict:
      return AdminBookingsError.TimeOffConflict;
    case ProblemCode.SquareUnavailable:
    case null:
      return AdminBookingsError.Down;
    default:
      return AdminBookingsError.Failed;
  }
}

/** The customers' bookings a refused time off lists under `bookings`, or none for any other failure. */
export function toTimeOffConflicts(error: unknown): AdminBookingDto[] {
  if (!(error instanceof HttpErrorResponse)) {
    return [];
  }
  return (error.error as { bookings?: AdminBookingDto[]; } | null)?.bookings ?? [];
}

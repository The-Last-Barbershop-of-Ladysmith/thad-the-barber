import { ProblemCode } from '../../../../shared/models/problem-code.model';
import { getProblemCode } from '../../../../shared/utils/problem.utils';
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
    case ProblemCode.SquareUnavailable:
    case null:
      return AdminBookingsError.Down;
    default:
      return AdminBookingsError.Failed;
  }
}

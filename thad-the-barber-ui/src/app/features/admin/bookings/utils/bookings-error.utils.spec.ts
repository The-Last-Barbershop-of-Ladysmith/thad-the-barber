import { HttpErrorResponse } from '@angular/common/http';
import { AdminBookingsError } from '../models/admin-bookings-error.model';
import { toAdminBookingsError, toTimeOffConflicts } from './bookings-error.utils';

function problem(status: number, code: string): HttpErrorResponse {
  return new HttpErrorResponse({
    status,
    error: { code },
  });
}

describe('toAdminBookingsError', (): void => {
  it.each([
    ['slot_unavailable', AdminBookingsError.SlotTaken],
    ['booking_started', AdminBookingsError.NotChangeable],
    ['booking_cancelled', AdminBookingsError.NotChangeable],
    ['booking_not_found', AdminBookingsError.NotChangeable],
    ['time_off_conflict', AdminBookingsError.TimeOffConflict],
    ['square_unavailable', AdminBookingsError.Down],
    ['internal_error', AdminBookingsError.Failed],
  ])('says %s as %s', (code: string, expected: AdminBookingsError): void => {
    expect(toAdminBookingsError(problem(409, code))).toBe(expected);
  });

  it('treats an answer that never came as Square being down', (): void => {
    expect(toAdminBookingsError(new HttpErrorResponse({ status: 0 }))).toBe(AdminBookingsError.Down);
  });
});

describe('toTimeOffConflicts', (): void => {
  it('reads the bookings a refused time off lists', (): void => {
    const listed: { id: string; }[] = [{ id: 'bk_1' }];

    expect(toTimeOffConflicts(new HttpErrorResponse({
      status: 409,
      error: {
        code: 'time_off_conflict',
        bookings: listed,
      },
    }))).toEqual(listed);
  });

  it('finds none in any other failure', (): void => {
    expect(toTimeOffConflicts(problem(409, 'slot_unavailable'))).toEqual([]);
    expect(toTimeOffConflicts(new HttpErrorResponse({ status: 0 }))).toEqual([]);
    expect(toTimeOffConflicts(new Error('boom'))).toEqual([]);
  });
});

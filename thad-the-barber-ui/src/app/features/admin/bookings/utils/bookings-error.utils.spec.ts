import { HttpErrorResponse } from '@angular/common/http';
import { AdminBookingsError } from '../models/admin-bookings-error.model';
import { toAdminBookingsError } from './bookings-error.utils';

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
    ['square_unavailable', AdminBookingsError.Down],
    ['internal_error', AdminBookingsError.Failed],
  ])('says %s as %s', (code: string, expected: AdminBookingsError): void => {
    expect(toAdminBookingsError(problem(409, code))).toBe(expected);
  });

  it('treats an answer that never came as Square being down', (): void => {
    expect(toAdminBookingsError(new HttpErrorResponse({ status: 0 }))).toBe(AdminBookingsError.Down);
  });
});

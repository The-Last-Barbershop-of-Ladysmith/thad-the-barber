import { HttpErrorResponse } from '@angular/common/http';
import { TextResult } from '../models/text-result.model';
import { toTextResult } from './text-result.utils';

function problem(status: number, code: string): HttpErrorResponse {
  return new HttpErrorResponse({
    status,
    error: { code },
  });
}

describe('toTextResult', (): void => {
  it.each([
    ['customer_has_no_phone', TextResult.NoPhone],
    ['customer_opted_out', TextResult.OptedOut],
    ['text_uncertain', TextResult.MaybeSent],
    ['booking_started', TextResult.NotChangeable],
    ['booking_cancelled', TextResult.NotChangeable],
    ['booking_not_found', TextResult.NotChangeable],
    ['texts_unavailable', TextResult.Failed],
    ['internal_error', TextResult.Failed],
  ])('says %s as %s', (code: string, expected: TextResult): void => {
    expect(toTextResult(problem(409, code))).toBe(expected);
  });

  it('treats an answer that never came as a failure', (): void => {
    expect(toTextResult(new HttpErrorResponse({ status: 0 }))).toBe(TextResult.Failed);
  });
});

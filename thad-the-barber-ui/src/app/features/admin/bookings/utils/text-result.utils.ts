import { ProblemCode } from '../../../../shared/models/problem-code.model';
import { getProblemCode } from '../../../../shared/utils/problem.utils';
import { TextResult } from '../models/text-result.model';

export function toTextResult(error: unknown): TextResult {
  switch (getProblemCode(error)) {
    case ProblemCode.CustomerHasNoPhone:
      return TextResult.NoPhone;
    case ProblemCode.CustomerOptedOut:
      return TextResult.OptedOut;
    case ProblemCode.TextUncertain:
      return TextResult.MaybeSent;
    case ProblemCode.BookingStarted:
    case ProblemCode.BookingCancelled:
    case ProblemCode.BookingNotFound:
      return TextResult.NotChangeable;
    default:
      return TextResult.Failed;
  }
}

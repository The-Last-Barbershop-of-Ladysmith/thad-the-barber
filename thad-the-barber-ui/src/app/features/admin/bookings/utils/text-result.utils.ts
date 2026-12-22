import { ProblemCode } from '../../../../shared/models/problem-code.model';
import { getProblemCode } from '../../../../shared/utils/problem.utils';
import { TextResult } from '../models/text-result.model';

/** What the details panel says for a failed Send confirmation text, by the API's problem `code`. */
export function toTextResult(error: unknown): TextResult {
  switch (getProblemCode(error)) {
    case ProblemCode.CustomerHasNoPhone:
      return TextResult.NoPhone;
    case ProblemCode.CustomerOptedOut:
      return TextResult.OptedOut;
    case ProblemCode.BookingStarted:
    case ProblemCode.BookingCancelled:
    case ProblemCode.BookingNotFound:
      return TextResult.NotChangeable;
    default:
      return TextResult.Failed;
  }
}

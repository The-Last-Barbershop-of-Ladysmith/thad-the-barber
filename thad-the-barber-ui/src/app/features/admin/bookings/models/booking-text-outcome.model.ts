import { TextResult } from './text-result.model';

/** The result of the Send confirmation text for one booking, kept until the owner opens another. */
export interface BookingTextOutcome {
  bookingId: string;
  result: TextResult;
}

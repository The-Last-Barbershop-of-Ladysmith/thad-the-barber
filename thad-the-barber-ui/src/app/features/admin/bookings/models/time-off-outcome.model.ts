import { TimeOffOutcomeKind } from './time-off-outcome-kind.model';

/** What the owner just did with time off, for the result panel. */
export interface TimeOffOutcome {
  kind: TimeOffOutcomeKind;
  count: number;
}

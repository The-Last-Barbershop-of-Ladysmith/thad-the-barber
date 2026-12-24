import { TimeOffRun } from './time-off-run.model';

/** The block the owner clicked. */
export interface TimeOffSelection {
  day: string;
  run: TimeOffRun;
}

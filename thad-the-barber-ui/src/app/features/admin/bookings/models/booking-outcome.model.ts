/** What the owner just did, for the result panel. */
export interface BookingOutcome {
  kind: 'moved' | 'cancelled';
  name: string;
  startAt: string;
}

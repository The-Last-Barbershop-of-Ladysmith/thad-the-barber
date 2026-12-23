/** Back-to-back time-off bookings on one day, drawn as one block: the ids to open up again, and its place on the day's clock. */
export interface TimeOffRun {
  bookingIds: string[];
  minutes: number;
  durationMinutes: number;
}

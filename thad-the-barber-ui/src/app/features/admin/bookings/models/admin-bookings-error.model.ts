/** What the calendar says went wrong, by the API's problem `code`. */
export enum AdminBookingsError {
  /** The time was taken meanwhile (`slot_unavailable`). */
  SlotTaken = 'slot-taken',
  /** The booking has started or was cancelled meanwhile (`booking_started`, `booking_cancelled`). */
  NotChangeable = 'not-changeable',
  /** Customers' bookings are in the way of the time off (`time_off_conflict`). */
  TimeOffConflict = 'time-off-conflict',
  /** Square didn't answer (`square_unavailable`, a network error). */
  Down = 'down',
  Failed = 'failed',
}

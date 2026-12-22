export enum TextResult {
  Sent = 'sent',
  NoPhone = 'no-phone',
  OptedOut = 'opted-out',
  /** The booking started, was cancelled or is gone (`booking_started`, `booking_cancelled`, `booking_not_found`). */
  NotChangeable = 'not-changeable',
  /** Twilio didn't answer, so the text may have gone and sending again could text the customer twice. */
  MaybeSent = 'maybe-sent',
  Failed = 'failed',
}

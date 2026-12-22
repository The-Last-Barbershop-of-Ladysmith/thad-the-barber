/** How the owner's last Send confirmation text ended. */
export enum TextResult {
  Sent = 'sent',
  /** The customer has no phone to text (`customer_has_no_phone`). */
  NoPhone = 'no-phone',
  /** The customer replied STOP (`customer_opted_out`). */
  OptedOut = 'opted-out',
  /** The booking started or was cancelled meanwhile. */
  NotChangeable = 'not-changeable',
  Failed = 'failed',
}

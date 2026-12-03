/** An open time the owner clicked: its day, its UTC instant to send back, and its place on the day's clock. */
export interface OpenSlotPick {
  day: string;
  startAt: string;
  minutes: number;
}

/** Where the Block time form starts: a day, and the open time that was clicked (null to block whole days). */
export interface BlockSeed {
  day: string;
  minutes: number | null;
}

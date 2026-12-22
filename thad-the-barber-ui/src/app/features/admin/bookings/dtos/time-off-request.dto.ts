/** `POST /api/admin/time-off`: shop days, and shop times (`HH:mm:ss`) for part of each day, both null for whole days. */
export interface TimeOffRequestDto {
  from: string;
  to: string;
  startTime: string | null;
  endTime: string | null;
}

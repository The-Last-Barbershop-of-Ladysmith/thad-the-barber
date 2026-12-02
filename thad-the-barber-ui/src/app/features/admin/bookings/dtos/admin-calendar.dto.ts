/** `GET /api/admin/calendar`: the shop's Google account and the calendar its bookings are copied to (#362). */
export interface AdminCalendarDto {
  account: string;
  calendarName: string;
}

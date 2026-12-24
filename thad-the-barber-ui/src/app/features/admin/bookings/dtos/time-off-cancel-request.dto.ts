/** `POST /api/admin/time-off/cancel`: the time-off bookings to open up again. */
export interface TimeOffCancelRequestDto {
  bookingIds: string[];
}

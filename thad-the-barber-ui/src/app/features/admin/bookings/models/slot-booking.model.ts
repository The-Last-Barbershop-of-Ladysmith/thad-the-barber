import { AdminBookingDto } from '../dtos/admin-booking.dto';

/** A booking placed on a day's clock. */
export interface SlotBooking {
  booking: AdminBookingDto;
  minutes: number;
  durationMinutes: number;
}

import { OpenSlot } from './open-slot.model';
import { SlotBooking } from './slot-booking.model';

export interface DaySummary {
  day: string;
  bookings: SlotBooking[];
  openSlots: OpenSlot[];
  /** Has opening hours on its weekday, so a blank day is time off rather than closed. */
  hasHours: boolean;
}

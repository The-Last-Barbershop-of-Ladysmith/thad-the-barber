import { AdminCustomerDto } from './admin-customer.dto';

/** `GET /api/admin/bookings`: UTC instants; `canChange` is false once it has started; `customer` is null when Square has none or for a time off. `note` is the customer's own text, and `isMadeOnThisSite` says the website made the booking. */
export interface AdminBookingDto {
  id: string;
  startAt: string;
  endAt: string;
  canChange: boolean;
  customer: AdminCustomerDto | null;
  isTimeOff: boolean;
  note: string | null;
  isMadeOnThisSite: boolean;
}

import { NewCustomerDto } from './new-customer.dto';

/** `POST /api/admin/bookings`: exactly one of `customerId` or `newCustomer`; `hasTextConsent` texts the customer a confirmation and a reminder. */
export interface AdminBookingRequestDto {
  startAt: string;
  idempotencyKey: string;
  customerId?: string;
  newCustomer?: NewCustomerDto;
  hasTextConsent?: boolean;
}

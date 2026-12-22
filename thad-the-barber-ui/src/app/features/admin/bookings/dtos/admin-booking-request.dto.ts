import { NewCustomerDto } from './new-customer.dto';

/** `POST /api/admin/bookings`: exactly one of `customerId` or `newCustomer` */
export interface AdminBookingRequestDto {
  startAt: string;
  idempotencyKey: string;
  customerId?: string;
  newCustomer?: NewCustomerDto;
  hasTextConsent: boolean;
}

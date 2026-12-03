/** The customer picked for a booking: an existing one by `id`, or a new one to create when it is booked. */
export interface PickedCustomer {
  id: string | null;
  name: string;
  phone: string | null;
}

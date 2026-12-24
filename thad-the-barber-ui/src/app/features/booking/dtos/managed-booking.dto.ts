/**
 * `GET /api/bookings/{id}`: the booking seen through its manage link, with the booker's own name, phone (E.164) and note.
 * `note` is only the customer's words; `canEditNote` is true while it can change and was made on this site.
 * `canChange` is false once it's cancelled or its start time has passed, by the server's clock (BR-07).
 */
export interface ManagedBooking {
  id: string;
  startAt: string;
  isCancelled: boolean;
  canChange: boolean;
  name: string | null;
  phone: string | null;
  note: string | null;
  canEditNote: boolean;
}

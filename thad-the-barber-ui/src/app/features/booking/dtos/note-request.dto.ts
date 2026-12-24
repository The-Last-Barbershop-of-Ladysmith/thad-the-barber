/** `PUT /api/bookings/{id}/note`: the customer's own words; blank clears them. */
export interface NoteRequest {
  note: string;
}

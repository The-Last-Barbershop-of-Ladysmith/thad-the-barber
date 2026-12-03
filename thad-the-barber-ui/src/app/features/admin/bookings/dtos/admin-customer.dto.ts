/** `GET /api/admin/customers`: a customer's name and phone only (E.164, or null when Square holds no US number). */
export interface AdminCustomerDto {
  id: string;
  name: string;
  phone: string | null;
}

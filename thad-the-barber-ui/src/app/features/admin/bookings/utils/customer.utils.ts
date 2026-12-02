import { toE164, toPhoneLinks } from '../../../../shared/utils/phone.utils';
import { MIN_NAME_LENGTH, PHONE_DIGITS } from '../config/bookings-paths';
import { AdminCustomerDto } from '../dtos/admin-customer.dto';
import { PickedCustomer } from '../models/picked-customer.model';

/** Runs of spaces become one and the ends are trimmed, as the API does. */
export function cleanName(name: string): string {
  return name.replace(/\s+/g, ' ').trim();
}

export function firstName(name: string): string {
  return cleanName(name).split(' ')[0] ?? '';
}

export function initialOf(name: string): string {
  return cleanName(name).charAt(0).toUpperCase();
}

/** The 10 digits of a US number typed any way, or null (a leading 1 is dropped). */
export function tenDigits(text: string): string | null {
  let digits: string = text.replace(/\D/g, '');
  if (digits.length === PHONE_DIGITS + 1 && digits.startsWith('1')) {
    digits = digits.slice(1);
  }
  return digits.length === PHONE_DIGITS ? digits : null;
}

/** Some digits and no letters, but not yet a whole number: the search says all 10 are needed. */
export function isPartialPhone(query: string): boolean {
  return query.trim() !== '' && !/[a-z]/i.test(query) && /\d/.test(query) && tenDigits(query) === null;
}

export function isNameValid(name: string): boolean {
  return cleanName(name).length >= MIN_NAME_LENGTH;
}

/** "(555) 010-0142" for an E.164 number, or the empty string for none. */
export function displayPhone(phone: string | null): string {
  return phone === null ? '' : toPhoneLinks(phone).display;
}

export function toPickedCustomer(customer: AdminCustomerDto): PickedCustomer {
  return {
    id: customer.id,
    name: cleanName(customer.name),
    phone: customer.phone,
  };
}

/** A customer to create: both fields valid, the phone in E.164. */
export function toNewCustomer(name: string, phoneText: string): PickedCustomer | null {
  const digits: string | null = tenDigits(phoneText);
  if (!isNameValid(name) || digits === null) {
    return null;
  }
  return {
    id: null,
    name: cleanName(name),
    phone: toE164(digits),
  };
}

/** The existing customer who already has this phone, if any: the warning that stops a second record. */
export function findByPhone(customers: readonly AdminCustomerDto[], phone: string | null): AdminCustomerDto | null {
  return customers.find((customer: AdminCustomerDto): boolean => customer.phone === phone) ?? null;
}

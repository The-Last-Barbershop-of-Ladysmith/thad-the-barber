import { AdminCustomerDto } from '../dtos/admin-customer.dto';
import {
  cleanName,
  displayPhone,
  findByPhone,
  firstName,
  initialOf,
  isNameValid,
  isPartialPhone,
  tenDigits,
  toNewCustomer,
  toPickedCustomer,
} from './customer.utils';

describe('customer utils', (): void => {
  it('collapses extra spaces in a name and takes the first name and initial from it', (): void => {
    expect(cleanName('  Marcus   Whitfield ')).toBe('Marcus Whitfield');
    expect(firstName('Marcus  Whitfield')).toBe('Marcus');
    expect(initialOf('  tomás brandt')).toBe('T');
  });

  it.each([
    ['5550100142', '5550100142'],
    ['(555) 010-0142', '5550100142'],
    ['+1 555.010.0142', '5550100142'],
    ['1-555-010-0142', '5550100142'],
    ['555010014', null],
    ['', null],
  ])('reads %s as %s', (typed: string, expected: string | null): void => {
    expect(tenDigits(typed)).toBe(expected);
  });

  it('calls some digits without a whole number partial, and a name or a whole number not', (): void => {
    expect(isPartialPhone('5550100')).toBe(true);
    expect(isPartialPhone('5550100142')).toBe(false);
    expect(isPartialPhone('chris')).toBe(false);
    expect(isPartialPhone('')).toBe(false);
  });

  it('needs a name of at least 2 characters once spaces are collapsed', (): void => {
    expect(isNameValid(' a ')).toBe(false);
    expect(isNameValid('Jo')).toBe(true);
  });

  it('makes a new customer only from a valid name and a 10-digit phone, in E.164', (): void => {
    expect(toNewCustomer(' Dev   Raman', '(555) 010-0150')).toEqual({
      id: null,
      name: 'Dev Raman',
      phone: '+15550100150',
    });
    expect(toNewCustomer('D', '5550100150')).toBeNull();
    expect(toNewCustomer('Dev Raman', '555')).toBeNull();
  });

  it('shows a phone as the owner reads it, and nothing for none', (): void => {
    expect(displayPhone('+15550100142')).toBe('(555) 010-0142');
    expect(displayPhone(null)).toBe('');
  });

  it('keeps a picked customer by id, and finds who already has a phone', (): void => {
    const customers: AdminCustomerDto[] = [
      {
        id: 'C1',
        name: 'Chris  Alvarez',
        phone: '+15550100142',
      },
    ];

    expect(toPickedCustomer(customers[0] ?? {
      id: '',
      name: '',
      phone: null,
    })).toEqual({
      id: 'C1',
      name: 'Chris Alvarez',
      phone: '+15550100142',
    });
    expect(findByPhone(customers, '+15550100142')?.id).toBe('C1');
    expect(findByPhone(customers, '+15550100143')).toBeNull();
  });
});

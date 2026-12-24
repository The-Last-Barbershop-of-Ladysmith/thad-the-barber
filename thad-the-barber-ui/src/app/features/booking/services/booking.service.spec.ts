import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BookingConfirmation } from '../dtos/booking-confirmation.dto';
import { BookingRequest } from '../dtos/booking-request.dto';
import { FoundBooking } from '../dtos/found-booking.dto';
import { VerifiedList } from '../dtos/verified-list.dto';
import { ManagedBooking } from '../dtos/managed-booking.dto';
import { BOOKINGS_URL, BookingService } from './booking.service';

describe(
  'BookingService',
  (): void => {
    beforeEach((): void => {
      TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    });

    afterEach((): void => {
      TestBed.inject(HttpTestingController).verify();
    });

    it(
      'posts the booking and returns its confirmation',
      (): void => {
        const request: BookingRequest = {
          startAt: '2026-10-03T20:30:00Z',
          name: 'Test',
          phone: '+15550100199',
          hasTextConsent: false,
          hasMarketingConsent: true,
          note: '',
          idempotencyKey: '00000000-0000-4000-8000-000000000001',
        };
        const confirmation: BookingConfirmation = {
          id: 'made-up-booking',
          startAt: request.startAt,
          manageToken: 'made-up-token',
        };
        let result: BookingConfirmation | undefined;
        TestBed.inject(BookingService).createBooking(request).subscribe((booking: BookingConfirmation): void => {
          result = booking;
        });

        const call: TestRequest = TestBed.inject(HttpTestingController).expectOne(BOOKINGS_URL);
        call.flush(confirmation, { status: 201, statusText: 'Created' });

        expect(call.request.method).toBe('POST');
        expect(call.request.body).toEqual(request);
        expect(result).toEqual(confirmation);
      },
    );

    it(
      'cancels and reschedules a booking with its manage token in the header only',
      (): void => {
        const managedBooking: ManagedBooking = {
          id: 'made-up-booking',
          startAt: '2026-10-03T20:30:00Z',
          isCancelled: true,
          canChange: false,
          name: null,
          phone: null,
          note: null,
          canEditNote: false,
        };
        const results: ManagedBooking[] = [];
        const service: BookingService = TestBed.inject(BookingService);
        service.cancelBooking('made-up-booking', 'made-up-token').subscribe((booking: ManagedBooking): void => {
          results.push(booking);
        });
        service
          .rescheduleBooking(
            'made-up-booking',
            'made-up-token',
            { startAt: '2026-10-04T20:00:00Z' },
          )
          .subscribe((booking: ManagedBooking): void => {
            results.push(booking);
          });

        const controller: HttpTestingController = TestBed.inject(HttpTestingController);
        const cancel: TestRequest = controller.expectOne(`${BOOKINGS_URL}/made-up-booking/cancel`);
        const reschedule: TestRequest = controller.expectOne(`${BOOKINGS_URL}/made-up-booking/reschedule`);
        cancel.flush(managedBooking);
        reschedule.flush(managedBooking);

        expect(cancel.request.method).toBe('POST');
        expect(cancel.request.headers.get('X-Manage-Token')).toBe('made-up-token');
        expect(reschedule.request.method).toBe('POST');
        expect(reschedule.request.body).toEqual({ startAt: '2026-10-04T20:00:00Z' });
        expect(reschedule.request.headers.get('X-Manage-Token')).toBe('made-up-token');
        expect(results).toEqual([managedBooking, managedBooking]);
      },
    );

    it(
      'gets a booking with its manage token in the header only, never the URL (BR-08)',
      (): void => {
        const managedBooking: ManagedBooking = {
          id: 'made-up/booking',
          startAt: '2026-10-03T20:30:00Z',
          isCancelled: false,
          canChange: true,
          name: null,
          phone: null,
          note: null,
          canEditNote: false,
        };
        let result: ManagedBooking | undefined;
        TestBed.inject(BookingService)
          .getBooking(managedBooking.id, 'made-up-token')
          .subscribe((booking: ManagedBooking): void => {
            result = booking;
          });

        const call: TestRequest = TestBed.inject(HttpTestingController).expectOne(`${BOOKINGS_URL}/made-up%2Fbooking`);
        call.flush(managedBooking);

        expect(call.request.method).toBe('GET');
        expect(call.request.headers.get('X-Manage-Token')).toBe('made-up-token');
        expect(call.request.urlWithParams).not.toContain('made-up-token');
        expect(result).toEqual(managedBooking);
      },
    );

    it(
      'asks for a code with the phone, and the lookup has nothing to return',
      (): void => {
        let isCompleted: boolean = false;
        TestBed.inject(BookingService).sendLookupCode({ phone: '+15555550123' }).subscribe({
          complete: (): void => {
            isCompleted = true;
          },
        });

        const call: TestRequest = TestBed.inject(HttpTestingController).expectOne(`${BOOKINGS_URL}/lookup/code`);
        call.flush(null, { status: 202, statusText: 'Accepted' });

        expect(call.request.method).toBe('POST');
        expect(call.request.body).toEqual({ phone: '+15555550123' });
        expect(isCompleted).toBe(true);
      },
    );

    it(
      'verifies the code and returns the found bookings with their lookup token, none of it in the URL',
      (): void => {
        const verifiedList: VerifiedList = {
          bookings: [
            {
              id: 'made-up-booking',
              startAt: '2026-10-03T20:30:00Z',
              manageToken: 'made-up-token',
            },
          ],
          lookupToken: 'made-up-lookup-token',
          expiresAt: '2026-10-03T20:45:00Z',
        };
        let result: VerifiedList | undefined;
        TestBed.inject(BookingService)
          .getVerifiedList({ phone: '+15555550123', code: '0042' })
          .subscribe((list: VerifiedList): void => {
            result = list;
          });

        const call: TestRequest = TestBed.inject(HttpTestingController).expectOne(`${BOOKINGS_URL}/lookup/verified-list`);
        call.flush(verifiedList);

        expect(call.request.method).toBe('POST');
        expect(call.request.body).toEqual({ phone: '+15555550123', code: '0042' });
        expect(call.request.url).not.toContain('0042');
        expect(result).toEqual(verifiedList);
      },
    );

    it(
      'refreshes the list with the lookup token in the header only',
      (): void => {
        const foundBookings: FoundBooking[] = [
          {
            id: 'made-up-booking',
            startAt: '2026-10-03T20:30:00Z',
            manageToken: 'made-up-token',
          },
        ];
        let result: FoundBooking[] | undefined;
        TestBed.inject(BookingService).refreshVerifiedList('made-up-lookup-token').subscribe((bookings: FoundBooking[]): void => {
          result = bookings;
        });

        const call: TestRequest = TestBed.inject(HttpTestingController).expectOne(`${BOOKINGS_URL}/lookup/verified-list`);
        call.flush(foundBookings);

        expect(call.request.method).toBe('GET');
        expect(call.request.headers.get('X-Lookup-Token')).toBe('made-up-lookup-token');
        expect(call.request.urlWithParams).not.toContain('made-up-lookup-token');
        expect(result).toEqual(foundBookings);
      },
    );
  },
);

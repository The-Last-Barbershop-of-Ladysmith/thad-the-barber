import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ContactReceipt } from '../dtos/contact-receipt.dto';
import { ContactRequest } from '../dtos/contact-request.dto';
import { CONTACT_URL, ContactService } from './contact.service';

describe(
  'ContactService',
  (): void => {
    const request: ContactRequest = {
      phone: '+15555550123',
      message: 'Made-up message.',
    };

    beforeEach((): void => {
      TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    });

    afterEach((): void => {
      TestBed.inject(HttpTestingController).verify();
    });

    it(
      'posts the message as a form and returns its receipt',
      async (): Promise<void> => {
        let receipt: ContactReceipt | undefined;
        TestBed.inject(ContactService).sendMessage(request, []).subscribe((sent: ContactReceipt): void => {
          receipt = sent;
        });

        const call: TestRequest = await expectCall();
        call.flush({ id: 'made-up-receipt' }, { status: 201, statusText: 'Created' });

        const form: FormData = call.request.body as FormData;
        expect(call.request.method).toBe('POST');
        expect(form.get('phone')).toBe(request.phone);
        expect(form.get('message')).toBe(request.message);
        expect(form.getAll('images')).toEqual([]);
        expect(receipt).toEqual({ id: 'made-up-receipt' });
      },
    );

    it(
      'sends each photo as a file under the same field',
      async (): Promise<void> => {
        // Not a picture the browser can draw, so shrinking leaves each file as it is.
        const photos: File[] = [
          new File(
            ['one'],
            'one.jpg',
            { type: 'image/jpeg' },
          ),
          new File(
            ['two'],
            'two.png',
            { type: 'image/png' },
          ),
        ];
        TestBed.inject(ContactService).sendMessage(request, photos).subscribe();

        const call: TestRequest = await expectCall();
        call.flush({ id: 'made-up-receipt' }, { status: 201, statusText: 'Created' });

        const sent: File[] = (call.request.body as FormData).getAll('images') as File[];
        expect(sent.map((file: File): string => file.name)).toEqual(['one.jpg', 'two.png']);
      },
    );

    /** The photos are shrunk first, which takes a moment, so the call isn't there yet. */
    function expectCall(): Promise<TestRequest> {
      return vi.waitFor((): TestRequest => TestBed.inject(HttpTestingController).expectOne(CONTACT_URL));
    }
  },
);

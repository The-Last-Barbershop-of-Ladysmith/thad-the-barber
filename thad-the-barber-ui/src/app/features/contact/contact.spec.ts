import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Navigation, Router, provideRouter } from '@angular/router';
import { Store, provideStore } from '@ngrx/store';
import { Subject } from 'rxjs';
import { TEST_SHOP } from '../../../testing/test-shop';
import { ProblemCode } from '../../shared/models/problem-code.model';
import { AppState } from '../../store/app.state';
import * as ShopActions from '../shop/state/shop.actions';
import { shopFeature } from '../shop/state/shop.feature';
import { By } from '@angular/platform-browser';
import { ConfirmationService } from 'primeng/api';
import { PhotoUpload } from '../../shared/components/photo-upload/photo-upload';
import { Contact } from './contact';
import { MAX_PHOTOS } from './config/contact-limits';
import { CONTACT_PROBLEM_NOTICES } from './config/contact-notices';
import { ContactReceipt } from './dtos/contact-receipt.dto';
import { ContactRequest } from './dtos/contact-request.dto';
import { ContactPrefill } from '../../shared/models/contact-prefill.model';
import { ContactService } from './services/contact.service';

const MADE_UP_PHONE_FIELD_VALUE: string = '(555) 555-0123';

describe(
  'Contact',
  (): void => {
    let fixture: ComponentFixture<Contact>;
    let sentRequests: ContactRequest[];
    let sentPhotos: File[][];
    let responses: Subject<ContactReceipt>[];

    beforeEach((): void => {
      sentRequests = [];
      sentPhotos = [];
      responses = [];
      TestBed.configureTestingModule({
        providers: [
          provideStore({ [shopFeature.name]: shopFeature.reducer }),
          provideRouter([]),
          ConfirmationService,
          {
            provide: ContactService,
            useValue: {
              sendMessage: (request: ContactRequest, photos: readonly File[]): Subject<ContactReceipt> => {
                const response: Subject<ContactReceipt> = new Subject<ContactReceipt>();
                sentRequests.push(request);
                sentPhotos.push([...photos]);
                responses.push(response);
                return response;
              },
            },
          },
        ],
      });
      TestBed.inject<Store<AppState>>(Store).dispatch(ShopActions.ShopInfoRequestSuccess({ shopInfo: TEST_SHOP }));
    });

    function openPage(prefill?: ContactPrefill): void {
      if (prefill) {
        vi.spyOn(TestBed.inject(Router), 'currentNavigation')
          .mockReturnValue({ extras: { state: prefill } } as unknown as Navigation);
      }
      fixture = TestBed.createComponent(Contact);
      fixture.detectChanges();
    }

    function byTestId(testId: string): HTMLElement | null {
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>(`[data-testid="${testId}"]`);
    }

    function textareaByTestId(testId: string): HTMLTextAreaElement | null {
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector<HTMLTextAreaElement>(`[data-testid="${testId}"]`);
    }

    function buttonByTestId(testId: string): HTMLButtonElement | null {
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>(`[data-testid="${testId}"]`);
    }

    function type(element: HTMLInputElement | HTMLTextAreaElement | null, text: string): void {
      if (!element) {
        throw new Error('No field to type in');
      }
      element.value = text;
      element.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    }

    function typePhone(): void {
      const phoneInput: HTMLInputElement | null = (fixture.nativeElement as HTMLElement)
        .querySelector<HTMLInputElement>('#contact-phone');
      // The input mask reads what was typed on a zero-delay timer.
      vi.useFakeTimers();
      type(phoneInput, MADE_UP_PHONE_FIELD_VALUE);
      vi.runOnlyPendingTimers();
      vi.useRealTimers();
      fixture.detectChanges();
    }

    function requiredMarkCount(): number {
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelectorAll('.required-mark').length;
    }

    function isSendDisabled(): boolean {
      return buttonByTestId('contact-send')?.disabled ?? true;
    }

    function submit(): void {
      byTestId('contact-form')?.dispatchEvent(new Event('submit'));
      fixture.detectChanges();
    }

    function answer(result: ContactReceipt): void {
      responses.at(-1)?.next(result);
      responses.at(-1)?.complete();
      fixture.detectChanges();
    }

    function fail(code: string | null, status: number): void {
      responses.at(-1)?.error(new HttpErrorResponse({
        status,
        error: code ? { code } : null,
      }));
      fixture.detectChanges();
    }

    function choosePhotos(photos: File[]): void {
      const photoUpload: PhotoUpload = fixture.debugElement
        .query(By.directive(PhotoUpload)).componentInstance as PhotoUpload;
      photoUpload.photosChange.emit(photos);
      fixture.detectChanges();
    }

    describe(
      'the form',
      (): void => {
        beforeEach((): void => {
          openPage();
        });

        it(
          'asks for a message and a phone number, and nothing else required',
          (): void => {
            const noteMark: number = 1;
            const requiredFields: number = 2;

            expect(requiredMarkCount()).toBe(noteMark + requiredFields);
            expect(byTestId('contact-name')).toBeNull();
            expect(byTestId('contact-email')).toBeNull();
            expect(byTestId('contact-category')).toBeNull();
          },
        );

        it(
          'cannot be sent without a message',
          (): void => {
            typePhone();

            expect(isSendDisabled()).toBe(true);
          },
        );

        it(
          'cannot be sent without a phone number',
          (): void => {
            type(textareaByTestId('contact-message'), 'Made-up question');

            expect(isSendDisabled()).toBe(true);
          },
        );

        it(
          'is sent with the phone as E.164 and no photos',
          (): void => {
            type(textareaByTestId('contact-message'), 'Made-up question');
            typePhone();
            submit();

            expect(sentRequests).toEqual([
              {
                phone: '+15555550123',
                message: 'Made-up question',
              },
            ]);
            expect(sentPhotos).toEqual([[]]);
          },
        );

        it(
          'is sent with the photos chosen',
          (): void => {
            const photo: File = new File(
              ['x'],
              'made-up.jpg',
              { type: 'image/jpeg' },
            );
            type(textareaByTestId('contact-message'), 'Made-up question');
            typePhone();
            choosePhotos([photo]);
            submit();

            expect(sentPhotos).toEqual([[photo]]);
          },
        );

        it(
          'never sends more photos than the API takes',
          (): void => {
            const photos: File[] = Array.from(
              { length: MAX_PHOTOS + 2 },
              (_: unknown, index: number): File => new File(
                ['x'],
                `made-up-${index}.jpg`,
                { type: 'image/jpeg' },
              ),
            );
            type(textareaByTestId('contact-message'), 'Made-up question');
            typePhone();
            choosePhotos(photos);
            submit();

            expect(sentPhotos[0]).toHaveLength(MAX_PHOTOS);
          },
        );
      },
    );

    describe(
      'a problem report opened from an error notice',
      (): void => {
        beforeEach((): void => {
          openPage({ page: '/book' });
        });

        it(
          'starts the message with the page it came from',
          (): void => {
            expect(textareaByTestId('contact-message')?.value).toBe('I ran into a problem on /book: ');
          },
        );
      },
    );

    describe(
      'an unsent draft',
      (): void => {
        function draft(): boolean {
          fixture.detectChanges();
          return fixture.componentInstance.hasUnsentDraft();
        }

        it(
          'is nothing while the form is untouched, even with a prefilled message',
          (): void => {
            openPage({ page: '/made-up-page' });

            expect(draft()).toBe(false);
          },
        );

        it(
          'is typed text or a chosen photo, but not blank space',
          (): void => {
            openPage();
            type(textareaByTestId('contact-message'), '   ');
            expect(draft()).toBe(false);

            type(textareaByTestId('contact-message'), 'Made-up feedback');
            expect(draft()).toBe(true);

            type(textareaByTestId('contact-message'), '');
            choosePhotos([
              new File(
                ['x'],
                'made-up.png',
                { type: 'image/png' },
              ),
            ]);
            expect(draft()).toBe(true);
          },
        );
      },
    );

    describe(
      'sending',
      (): void => {
        beforeEach((): void => {
          openPage();
          type(textareaByTestId('contact-message'), 'Made-up feedback');
          typePhone();
          submit();
        });

        it(
          'locks the form and sends nothing twice',
          (): void => {
            submit();

            expect(textareaByTestId('contact-message')?.disabled).toBe(true);
            expect(isSendDisabled()).toBe(true);
            expect(sentRequests).toHaveLength(1);
          },
        );

        it(
          'replaces the form with a thank-you once it is sent',
          (): void => {
            answer({ id: 'made-up-receipt' });

            expect(byTestId('contact-sent')).not.toBeNull();
            expect(byTestId('contact-form')).toBeNull();
          },
        );

        it(
          'offers a blank form for another message once one is sent',
          (): void => {
            answer({ id: 'made-up-receipt' });

            buttonByTestId('contact-write-another')?.click();

            expect(byTestId('contact-sent')).toBeNull();
            expect(textareaByTestId('contact-message')?.value).toBe('');
            expect(textareaByTestId('contact-message')?.disabled).toBe(false);
            expect(isSendDisabled()).toBe(true);
          },
        );

        it(
          'keeps the form and shows a notice when it fails',
          (): void => {
            fail(
              null,
              500,
            );

            expect(byTestId('contact-notice')).not.toBeNull();
            expect(textareaByTestId('contact-message')?.value).toBe('Made-up feedback');
            expect(isSendDisabled()).toBe(false);
          },
        );

        it(
          'shows its own notice for a rate limit',
          (): void => {
            fail(
              ProblemCode.RateLimited,
              429,
            );

            expect(byTestId('contact-notice')?.textContent).toContain(CONTACT_PROBLEM_NOTICES[ProblemCode.RateLimited]?.text);
          },
        );

        it(
          'shows its own notice for a photo the API refuses',
          (): void => {
            fail(
              ProblemCode.InvalidImage,
              400,
            );

            expect(byTestId('contact-notice')?.textContent).toContain(CONTACT_PROBLEM_NOTICES[ProblemCode.InvalidImage]?.text);
          },
        );
      },
    );
  },
);

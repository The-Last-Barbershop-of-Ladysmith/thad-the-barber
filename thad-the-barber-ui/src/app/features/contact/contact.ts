import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  Injector,
  Signal,
  WritableSignal,
  afterNextRender,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { TextareaModule } from 'primeng/textarea';
import { map } from 'rxjs';
import { NoticeMessage } from '../../shared/components/notice-message/notice-message';
import { PhoneField } from '../../shared/components/phone-field/phone-field';
import { PhotoUpload } from '../../shared/components/photo-upload/photo-upload';
import { TitledPage } from '../../shared/components/titled-page/titled-page';
import { ContactPrefill } from '../../shared/models/contact-prefill.model';
import { Notice } from '../../shared/models/notice.model';
import { PhoneLinks } from '../../shared/models/phone-links.model';
import { toProblemNotice } from '../../shared/utils/problem.utils';
import { askBeforeUnloadWhile } from '../../shared/utils/before-unload.utils';
import { PHONE_VALIDATORS } from '../../shared/validators/form.validators';
import { AppState } from '../../store/app.state';
import { shopFeature } from '../shop/state/shop.feature';
import { MAX_PHOTOS, MESSAGE_MAX_LENGTH, PHOTO_ACCEPT } from './config/contact-limits';
import { CONTACT_FAILED_NOTICE, CONTACT_PROBLEM_NOTICES, CONTACT_SENT_NOTICE } from './config/contact-notices';
import { ContactLeaveConfirmable } from './models/contact-leave-confirmable.model';
import { ContactFormValue } from './models/contact-form-value.model';
import { ContactService } from './services/contact.service';
import { toContactPrefill, toPrefilledMessage } from './utils/contact-prefill.utils';
import { toContactRequest } from './utils/contact-request.utils';

type ContactForm = FormGroup<{
  message: FormControl<string>;
  phone: FormControl<string>;
}>;

@Component({
  selector: 'app-contact',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonModule,
    ConfirmDialogModule,
    TextareaModule,
    TitledPage,
    NoticeMessage,
    PhoneField,
    PhotoUpload,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './contact.html',
  styleUrl: './contact.scss',
})
export class Contact implements ContactLeaveConfirmable {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  private readonly contactService: ContactService = inject(ContactService);
  private readonly router: Router = inject(Router);
  private readonly injector: Injector = inject(Injector);
  private readonly destroyRef: DestroyRef = inject(DestroyRef);

  protected readonly phoneLinks: Signal<PhoneLinks> = this.store.selectSignal(shopFeature.selectPhoneLinks);
  protected readonly bookingUrl: Signal<string> = this.store.selectSignal(shopFeature.selectBookingUrl);
  readonly isSending: WritableSignal<boolean> = signal(false);
  protected readonly isSent: WritableSignal<boolean> = signal(false);
  protected readonly notice: WritableSignal<Notice | null> = signal(null);
  protected readonly photos: WritableSignal<File[]> = signal([]);

  protected readonly sentNotice: Notice = CONTACT_SENT_NOTICE;
  protected readonly messageMaxLength: number = MESSAGE_MAX_LENGTH;
  protected readonly maxPhotos: number = MAX_PHOTOS;
  protected readonly photoAccept: string = PHOTO_ACCEPT;

  protected readonly contactForm: ContactForm = new FormGroup({
    message: new FormControl('', {
      nonNullable: true,
      validators: [
        Validators.required,
        Validators.pattern(/\S/),
      ],
    }),
    phone: new FormControl('', {
      nonNullable: true,
      validators: PHONE_VALIDATORS,
    }),
  });
  private readonly contactFormValue: Signal<ContactFormValue> = toSignal(
    this.contactForm.valueChanges.pipe(map((): ContactFormValue => this.contactForm.getRawValue())),
    { initialValue: this.contactForm.getRawValue() },
  );

  // `invalid`, not `valid`: a disabled form is never valid. Reading the form's value makes the check run again as the
  // visitor types, since validity itself isn't a signal.
  protected readonly canSend: Signal<boolean> = computed((): boolean => {
    this.contactFormValue();
    return !this.contactForm.invalid && !this.isSending();
  });

  // A prefilled message that hasn't been touched isn't a draft; the form turns dirty only when the visitor types.
  readonly hasUnsentDraft: Signal<boolean> = computed((): boolean => {
    const { message, phone }: ContactFormValue = this.contactFormValue();
    const hasTypedText: boolean = this.contactForm.dirty && (message.trim() !== '' || phone !== '');
    return !this.isSent() && (hasTypedText || this.photos().length > 0);
  });

  constructor() {
    this.fillFromNavigationState();
    askBeforeUnloadWhile(this.hasUnsentDraft);
  }

  protected writeAnother(): void {
    this.contactForm.reset();
    this.contactForm.enable({ emitEvent: false });
    this.photos.set([]);
    this.notice.set(null);
    this.isSent.set(false);
  }

  protected send(): void {
    if (!this.canSend()) {
      return;
    }
    this.isSending.set(true);
    this.notice.set(null);
    // Without events, so locking and unlocking doesn't count as the visitor typing.
    this.contactForm.disable({ emitEvent: false });
    this.contactService.sendMessage(toContactRequest(this.contactForm.getRawValue()), this.photos())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (): void => {
          this.isSending.set(false);
          this.isSent.set(true);
          this.focusSentNotice();
        },
        error: (error: unknown): void => {
          this.isSending.set(false);
          this.contactForm.enable({ emitEvent: false });
          this.notice.set(toProblemNotice(
            error,
            CONTACT_PROBLEM_NOTICES,
            CONTACT_FAILED_NOTICE,
          ));
        },
      });
  }

  /** The photos stay listed when a send fails, so a retry needn't choose them again. */
  protected setPhotos(photos: File[]): void {
    this.photos.set(photos.slice(0, MAX_PHOTOS));
  }

  private fillFromNavigationState(): void {
    const prefill: ContactPrefill | null = toContactPrefill(this.router.currentNavigation()?.extras.state);
    if (prefill) {
      this.contactForm.patchValue({ message: toPrefilledMessage(prefill) });
    }
  }

  private focusSentNotice(): void {
    afterNextRender(
      (): void => {
        document.getElementById('contact-sent')?.focus();
      },
      { injector: this.injector },
    );
  }
}

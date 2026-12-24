import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  InputSignal,
  OutputEmitterRef,
  WritableSignal,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { TextareaModule } from 'primeng/textarea';
import { finalize } from 'rxjs';
import { NoticeMessage } from '../../../../shared/components/notice-message/notice-message';
import { Notice } from '../../../../shared/models/notice.model';
import { toProblemNotice } from '../../../../shared/utils/problem.utils';
import { BOOKING_CHANGED_NOTICE, NOTE_FAILED_NOTICE, NOTE_PROBLEM_NOTICES } from '../../config/booking-notices';
import { NOTE_MAX_LENGTH } from '../../config/note-limits';
import { ManagedBooking } from '../../dtos/managed-booking.dto';
import { BookingService } from '../../services/booking.service';

/** The booker's note on the manage page: shown as written, and editable while the booking can still change. */
@Component({
  selector: 'app-manage-note',
  imports: [
    ReactiveFormsModule,
    ButtonModule,
    TextareaModule,
    NoticeMessage,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './manage-note.html',
  styleUrl: './manage-note.scss',
})
export class ManageNote {
  readonly bookingId: InputSignal<string> = input.required<string>();
  readonly manageToken: InputSignal<string> = input.required<string>();
  readonly booking: InputSignal<ManagedBooking> = input.required<ManagedBooking>();
  readonly saved: OutputEmitterRef<ManagedBooking> = output<ManagedBooking>();
  readonly changed: OutputEmitterRef<void> = output();

  private readonly bookingService: BookingService = inject(BookingService);
  private readonly messageService: MessageService = inject(MessageService);
  private readonly destroyRef: DestroyRef = inject(DestroyRef);

  protected readonly noteMaxLength: number = NOTE_MAX_LENGTH;
  protected readonly noteControl: FormControl<string> = new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(NOTE_MAX_LENGTH)],
  });
  protected readonly isEditing: WritableSignal<boolean> = signal(false);
  protected readonly isSaving: WritableSignal<boolean> = signal(false);
  protected readonly saveNotice: WritableSignal<Notice | null> = signal(null);

  protected edit(): void {
    this.noteControl.setValue(this.booking().note ?? '');
    this.saveNotice.set(null);
    this.isEditing.set(true);
  }

  protected cancelEdit(): void {
    this.isEditing.set(false);
    this.saveNotice.set(null);
  }

  protected save(): void {
    this.isSaving.set(true);
    this.noteControl.disable();
    this.saveNotice.set(null);
    this.bookingService
      .updateNote(
        this.bookingId(),
        this.manageToken(),
        { note: this.noteControl.value.trim() },
      )
      .pipe(
        finalize((): void => {
          this.isSaving.set(false);
          this.noteControl.enable();
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (managedBooking: ManagedBooking): void => {
          this.isEditing.set(false);
          this.saved.emit(managedBooking);
          this.messageService.add({ severity: 'success', summary: 'Note saved' });
        },
        error: (error: unknown): void => {
          const notice: Notice = toProblemNotice(
            error,
            NOTE_PROBLEM_NOTICES,
            NOTE_FAILED_NOTICE,
          );
          if (notice === BOOKING_CHANGED_NOTICE) {
            this.changed.emit();
            return;
          }
          this.saveNotice.set(notice);
        },
      });
  }
}

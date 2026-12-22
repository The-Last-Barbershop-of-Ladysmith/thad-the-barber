import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  Signal,
  WritableSignal,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import {
  formatLongDate,
  formatMinutes,
  fromIsoDate,
  toIsoDateIn,
  weekTimeIn,
} from '../../../../../shared/utils/date.utils';
import { toPhoneLinks } from '../../../../../shared/utils/phone.utils';
import { PhoneLinks } from '../../../../../shared/models/phone-links.model';
import { AppState } from '../../../../../store/app.state';
import { AdminBookingDto } from '../../dtos/admin-booking.dto';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { BookingTextOutcome } from '../../models/booking-text-outcome.model';
import { TextResult } from '../../models/text-result.model';
import { AdminBookingsService } from '../../services/admin-bookings.service';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';
import { cleanName } from '../../utils/customer.utils';
import { toTextResult } from '../../utils/text-result.utils';

/** A booking's customer and time, their phone as a link with Call and Text beside it, and Reschedule and Cancel. */
@Component({
  selector: 'app-booking-details',
  imports: [ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './booking-details.html',
})
export class BookingDetails {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  private readonly service: AdminBookingsService = inject(AdminBookingsService);
  private readonly destroyRef: DestroyRef = inject(DestroyRef);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly isConfirmingCancel: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly isSubmitting: Signal<boolean> = this.store.selectSignal(adminBookingsFeature.selectIsSubmitting);
  protected readonly error: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectSubmitError);
  protected readonly errors: typeof AdminBookingsError = AdminBookingsError;
  protected readonly textResults: typeof TextResult = TextResult;
  protected readonly isTexting: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly textOutcome: WritableSignal<BookingTextOutcome | null> = signal<BookingTextOutcome | null>(null);
  protected readonly textResult: Signal<TextResult | null> = computed((): TextResult | null => {
    const outcome: BookingTextOutcome | null = this.textOutcome();
    if (this.isConfirmingCancel()) {
      return null;
    }
    return outcome?.bookingId === this.state.detail()?.id ? (outcome?.result ?? null) : null;
  });
  protected readonly isTextSent: Signal<boolean> = computed((): boolean => this.textResult() === TextResult.Sent);

  protected name(booking: AdminBookingDto): string {
    return cleanName(booking.customer?.name ?? 'No customer');
  }

  protected links(booking: AdminBookingDto): PhoneLinks | null {
    return booking.customer?.phone ? toPhoneLinks(booking.customer.phone) : null;
  }

  protected day(booking: AdminBookingDto): string {
    return formatLongDate(fromIsoDate(toIsoDateIn(this.state.timeZone(), new Date(booking.startAt))));
  }

  protected range(booking: AdminBookingDto): string {
    const start: number = weekTimeIn(this.state.timeZone(), new Date(booking.startAt)).minutes;
    const end: number = weekTimeIn(this.state.timeZone(), new Date(booking.endAt)).minutes;
    return `${formatMinutes(start)} to ${formatMinutes(end)}, shop time`;
  }

  protected cancel(booking: AdminBookingDto): void {
    this.store.dispatch(AdminBookingsActions.AdminBookingCancel({ booking }));
  }

  protected sendText(booking: AdminBookingDto): void {
    this.isTexting.set(true);
    this.service.textConfirmation(booking.id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (): void => {
        this.isTexting.set(false);
        this.textOutcome.set({ bookingId: booking.id, result: TextResult.Sent });
      },
      error: (error: unknown): void => {
        this.isTexting.set(false);
        this.textOutcome.set({ bookingId: booking.id, result: toTextResult(error) });
      },
    });
  }

  protected keep(): void {
    this.isConfirmingCancel.set(false);
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
  }
}

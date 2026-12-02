import { ChangeDetectionStrategy, Component, Signal, WritableSignal, inject, signal } from '@angular/core';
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
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';
import { cleanName } from '../../utils/customer.utils';

/** A booking's customer and time, their phone as a link with Call and Text beside it, and Reschedule and Cancel. */
@Component({
  selector: 'app-booking-details',
  imports: [ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './booking-details.html',
})
export class BookingDetails {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly isConfirmingCancel: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly isSubmitting: Signal<boolean> = this.store.selectSignal(adminBookingsFeature.selectIsSubmitting);
  protected readonly error: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectSubmitError);
  protected readonly errors: typeof AdminBookingsError = AdminBookingsError;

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

  protected keep(): void {
    this.isConfirmingCancel.set(false);
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
  }
}

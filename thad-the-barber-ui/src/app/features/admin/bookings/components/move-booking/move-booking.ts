import { ChangeDetectionStrategy, Component, Signal, inject } from '@angular/core';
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
import { AppState } from '../../../../../store/app.state';
import { AdminBookingDto } from '../../dtos/admin-booking.dto';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { OpenSlotPick } from '../../models/open-slot-pick.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';
import { cleanName } from '../../utils/customer.utils';

/** The confirmation of a move: who, from when to when, then Move booking. */
@Component({
  selector: 'app-move-booking',
  imports: [ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './move-booking.html',
})
export class MoveBooking {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly isSubmitting: Signal<boolean> = this.store.selectSignal(adminBookingsFeature.selectIsSubmitting);
  protected readonly error: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectSubmitError);
  protected readonly errors: typeof AdminBookingsError = AdminBookingsError;

  protected name(booking: AdminBookingDto): string {
    return cleanName(booking.customer?.name ?? '');
  }

  protected phone(booking: AdminBookingDto): string {
    return booking.customer?.phone ? toPhoneLinks(booking.customer.phone).display : '';
  }

  protected fromDay(booking: AdminBookingDto): string {
    return formatLongDate(fromIsoDate(toIsoDateIn(this.state.timeZone(), new Date(booking.startAt))));
  }

  protected fromRange(booking: AdminBookingDto): string {
    const start: number = weekTimeIn(this.state.timeZone(), new Date(booking.startAt)).minutes;
    const end: number = weekTimeIn(this.state.timeZone(), new Date(booking.endAt)).minutes;
    return `${formatMinutes(start)} to ${formatMinutes(end)}, shop time`;
  }

  protected toDay(target: OpenSlotPick): string {
    return formatLongDate(fromIsoDate(target.day));
  }

  protected toRange(booking: AdminBookingDto, target: OpenSlotPick): string {
    const length: number = Math.round((Date.parse(booking.endAt) - Date.parse(booking.startAt)) / 60_000);
    return `${formatMinutes(target.minutes)} to ${formatMinutes(target.minutes + length)}, shop time`;
  }

  protected move(booking: AdminBookingDto, target: OpenSlotPick): void {
    this.store.dispatch(AdminBookingsActions.AdminBookingMove({
      id: booking.id,
      startAt: target.startAt,
    }));
  }

  protected chooseAnother(): void {
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
    this.state.chooseAnotherMoveTime();
  }
}

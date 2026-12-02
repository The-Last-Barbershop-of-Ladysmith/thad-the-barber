import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import {
  formatMinutes,
  formatShortDate,
  fromIsoDate,
  toIsoDateIn,
  weekTimeIn,
} from '../../../../../shared/utils/date.utils';
import { AdminBookingDto } from '../../dtos/admin-booking.dto';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import { cleanName } from '../../utils/customer.utils';

/** Over the calendar while a booking is being moved: who, from when, and a way out. */
@Component({
  selector: 'app-move-bar',
  imports: [ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './move-bar.html',
  styleUrl: './move-bar.scss',
})
export class MoveBar {
  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);

  protected name(booking: AdminBookingDto): string {
    return cleanName(booking.customer?.name ?? '');
  }

  protected from(booking: AdminBookingDto): string {
    const date: Date = new Date(booking.startAt);
    const day: string = formatShortDate(fromIsoDate(toIsoDateIn(this.state.timeZone(), date)));
    return `${day}, ${formatMinutes(weekTimeIn(this.state.timeZone(), date).minutes)}`;
  }
}

import { ChangeDetectionStrategy, Component, ViewEncapsulation } from '@angular/core';

/**
 * The classes the calendar's sheets share (notices, results, the picked customer, the detail list, call and text links).
 * They load with the Bookings page, not with the rest of the admin area, and are not encapsulated so the PrimeNG drawer,
 * which renders outside the page, gets them too.
 */
@Component({
  selector: 'app-calendar-styles',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  template: '',
  styleUrl: './calendar-styles.scss',
})
export class CalendarStyles {}

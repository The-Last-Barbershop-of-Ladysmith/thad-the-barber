import { ChangeDetectionStrategy, Component, ViewEncapsulation } from '@angular/core';

/**
 * The classes the calendar's buttons, jump-to menu and sheets share. The PrimeNG popover and drawer render outside the
 * page, so these are not encapsulated.
 */
@Component({
  selector: 'app-calendar-sheet-styles',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  template: '',
  styleUrl: './calendar-sheet-styles.scss',
})
export class CalendarSheetStyles {}

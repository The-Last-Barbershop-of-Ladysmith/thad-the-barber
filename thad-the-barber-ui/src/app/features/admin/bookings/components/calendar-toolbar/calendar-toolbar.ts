import { ChangeDetectionStrategy, Component, computed, inject, Signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { PopoverModule } from 'primeng/popover';
import { SelectButtonModule } from 'primeng/selectbutton';
import { fromIsoDate, toIsoDate } from '../../../../../shared/utils/date.utils';
import { CalendarView } from '../../models/calendar-view.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import { rangeLabel } from '../../utils/calendar.utils';

/** Day, Week and Month, the date picker on the title, Today and the Link calendar button. */
@Component({
  selector: 'app-calendar-toolbar',
  imports: [
    FormsModule,
    ButtonModule,
    DatePickerModule,
    PopoverModule,
    SelectButtonModule,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './calendar-toolbar.html',
  styleUrl: './calendar-toolbar.scss',
})
export class CalendarToolbar {
  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly views: { label: string; value: CalendarView; }[] = [
    {
      label: 'Day',
      value: CalendarView.Day,
    },
    {
      label: 'Week',
      value: CalendarView.Week,
    },
    {
      label: 'Month',
      value: CalendarView.Month,
    },
  ];
  // Computed: a fresh Date on every pass would reset the picker to the anchor month.
  protected readonly minDate: Signal<Date> = computed((): Date => fromIsoDate(this.state.today()));
  protected readonly maxDate: Signal<Date> = computed((): Date => fromIsoDate(this.state.lastDay()));
  protected readonly anchorDate: Signal<Date> = computed((): Date => fromIsoDate(this.state.anchor()));

  protected label(): string {
    return rangeLabel(this.state.view(), this.state.anchor());
  }

  protected onView(view: CalendarView | null): void {
    if (view !== null) {
      this.state.setView(view);
    }
  }

  protected jumpToDate(date: Date, popover: { hide: () => void; }): void {
    this.state.goTo(toIsoDate(date));
    popover.hide();
  }
}

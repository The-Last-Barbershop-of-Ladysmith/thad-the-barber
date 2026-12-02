import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { PopoverModule } from 'primeng/popover';
import { SelectButtonModule } from 'primeng/selectbutton';
import { addDays, fromIsoDate, toIsoDate, toIsoDateIn } from '../../../../../shared/utils/date.utils';
import { NextTimesService } from '../../../../home/services/next-times.service';
import { CalendarView } from '../../models/calendar-view.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import { rangeLabel } from '../../utils/calendar.utils';

const NEXT_WEEK_DAYS: number = 7;
const IN_TWO_WEEKS_DAYS: number = 14;

/** Day, Week and Month, the jump-to menu on the title, Today and the Link calendar button. */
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
  private readonly nextTimes: NextTimesService = inject(NextTimesService);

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

  protected label(): string {
    return rangeLabel(this.state.view(), this.state.anchor());
  }

  protected onView(view: CalendarView | null): void {
    if (view !== null) {
      this.state.setView(view);
    }
  }

  protected minDate(): Date {
    return fromIsoDate(this.state.today());
  }

  protected maxDate(): Date {
    return fromIsoDate(this.state.lastDay());
  }

  protected anchorDate(): Date {
    return fromIsoDate(this.state.anchor());
  }

  protected jumpToDate(date: Date, popover: { hide: () => void; }): void {
    this.state.goTo(toIsoDate(date));
    popover.hide();
  }

  protected jumpBy(days: number, popover: { hide: () => void; }): void {
    this.state.goTo(toIsoDate(addDays(fromIsoDate(this.state.today()), days)));
    popover.hide();
  }

  protected today(popover: { hide: () => void; }): void {
    this.jumpBy(0, popover);
  }

  protected tomorrow(popover: { hide: () => void; }): void {
    this.jumpBy(1, popover);
  }

  protected nextWeek(popover: { hide: () => void; }): void {
    this.jumpBy(NEXT_WEEK_DAYS, popover);
  }

  protected inTwoWeeks(popover: { hide: () => void; }): void {
    this.jumpBy(IN_TWO_WEEKS_DAYS, popover);
  }

  protected nextOpenTime(popover: { hide: () => void; }): void {
    this.nextTimes.getNextTimes().subscribe((times: string[]): void => {
      const first: string | undefined = times[0];
      if (first !== undefined) {
        this.state.goTo(toIsoDateIn(this.state.timeZone(), new Date(first)));
      }
      popover.hide();
    });
  }
}

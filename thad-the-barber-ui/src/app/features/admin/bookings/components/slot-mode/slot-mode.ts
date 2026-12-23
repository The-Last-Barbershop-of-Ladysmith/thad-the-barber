import { ChangeDetectionStrategy, Component, Signal, computed, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SelectButtonModule } from 'primeng/selectbutton';
import { CalendarPanel } from '../../models/calendar-panel.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';

/** Book a customer or block the picked open time: the choice at the top of both sheets. */
@Component({
  selector: 'app-slot-mode',
  imports: [FormsModule, SelectButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './slot-mode.html',
})
export class SlotMode {
  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly modes: { label: string; value: CalendarPanel; }[] = [
    {
      label: 'Book a customer',
      value: CalendarPanel.Book,
    },
    {
      label: 'Block time',
      value: CalendarPanel.BlockTime,
    },
  ];
  protected readonly isShown: Signal<boolean> = computed((): boolean => this.state.openSlot() !== null);

  protected onMode(mode: CalendarPanel | null): void {
    if (mode === CalendarPanel.BlockTime) {
      this.state.blockPickedTime();
    } else if (mode === CalendarPanel.Book) {
      this.state.bookPickedTime();
    }
  }
}

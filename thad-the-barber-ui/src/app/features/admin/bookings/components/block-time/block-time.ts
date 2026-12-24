import { ChangeDetectionStrategy, Component, Signal, WritableSignal, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import {
  formatLongDate,
  formatMinutes,
  formatShortDate,
  fromIsoDate,
  toIsoDate,
} from '../../../../../shared/utils/date.utils';
import { AppState } from '../../../../../store/app.state';
import { BookingSettings } from '../../../../shop/models/booking-settings.model';
import { shopFeature } from '../../../../shop/state/shop.feature';
import { MAX_TIME_OFF_DAYS, TIME_OFF_STEP_MINUTES } from '../../config/bookings-paths';
import { AdminBookingDto } from '../../dtos/admin-booking.dto';
import { TimeOffRequestDto } from '../../dtos/time-off-request.dto';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { BlockDateField } from '../../models/block-date-field.model';
import { BlockSeed } from '../../models/block-seed.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';
import { GridBounds, gridBounds } from '../../utils/calendar.utils';
import { cleanName } from '../../utils/customer.utils';
import { daysBetween, findBookingsInTheWay, timeChoices, toTimeOfDay } from '../../utils/time-off.utils';
import { SlotMode } from '../slot-mode/slot-mode';

const DEFAULT_SLOT_MINUTES: number = 30;
const MAX_LISTED_BOOKINGS: number = 8;

interface TimeChoice {
  label: string;
  value: number;
}

/** Closes whole days or part of a day. A customer's booking in the way stops it and is listed, so the owner moves it first. */
@Component({
  selector: 'app-block-time',
  imports: [
    FormsModule,
    ButtonModule,
    CheckboxModule,
    DatePickerModule,
    InputTextModule,
    SelectModule,
    SlotMode,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './block-time.html',
})
export class BlockTime {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  private readonly seed: BlockSeed | null = this.state.blockSeed();
  private readonly seedMinutes: number | null = this.seed?.minutes ?? null;
  private readonly startDay: string = this.seed?.day ?? this.state.today();
  private readonly bookingSettings: Signal<BookingSettings | null> = this.store.selectSignal(shopFeature.selectBookingSettings);
  private readonly slotMinutes: Signal<number> = computed(
    (): number => this.bookingSettings()?.slotMinutes ?? DEFAULT_SLOT_MINUTES,
  );
  private readonly bounds: Signal<GridBounds> = computed((): GridBounds => gridBounds(this.state.hours()));
  private readonly defaultStartMinutes: number = this.seedMinutes ?? this.bounds().start;

  protected readonly fromDate: WritableSignal<Date> = signal<Date>(fromIsoDate(this.startDay));
  protected readonly toDate: WritableSignal<Date> = signal<Date>(fromIsoDate(this.startDay));
  protected readonly isAllDay: WritableSignal<boolean> = signal<boolean>(this.seedMinutes === null);
  protected readonly startMinutes: WritableSignal<number> = signal<number>(this.defaultStartMinutes);
  protected readonly endMinutes: WritableSignal<number> = signal<number>(
    this.defaultStartMinutes + DEFAULT_SLOT_MINUTES,
  );
  protected readonly isSubmitting: Signal<boolean> = this.store.selectSignal(adminBookingsFeature.selectIsSubmitting);
  protected readonly error: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectSubmitError);
  protected readonly serverConflicts: Signal<AdminBookingDto[]> = this.store.selectSignal(adminBookingsFeature.selectTimeOffConflicts);
  protected readonly errors: typeof AdminBookingsError = AdminBookingsError;
  protected readonly minDate: Signal<Date> = computed((): Date => fromIsoDate(this.state.today()));
  protected readonly maxDate: Signal<Date> = computed((): Date => fromIsoDate(this.state.lastDay()));
  protected readonly fromDay: Signal<string> = computed((): string => toIsoDate(this.fromDate()));
  protected readonly toDay: Signal<string> = computed((): string => toIsoDate(this.toDate()));
  protected readonly fromLabel: Signal<string> = computed((): string => formatShortDate(this.fromDate()));
  protected readonly toLabel: Signal<string> = computed((): string => formatShortDate(this.toDate()));
  protected readonly openField: WritableSignal<BlockDateField | null> = signal<BlockDateField | null>(null);
  protected readonly fields: typeof BlockDateField = BlockDateField;
  protected readonly maxListed: number = MAX_LISTED_BOOKINGS;

  protected readonly startChoices: Signal<TimeChoice[]> = computed((): TimeChoice[] =>
    this.toChoices(timeChoices(
      this.bounds().start,
      this.bounds().end - TIME_OFF_STEP_MINUTES,
      TIME_OFF_STEP_MINUTES,
    )));
  protected readonly endChoices: Signal<TimeChoice[]> = computed((): TimeChoice[] =>
    this.toChoices(timeChoices(
      this.startMinutes() + TIME_OFF_STEP_MINUTES,
      this.bounds().end,
      TIME_OFF_STEP_MINUTES,
    )));
  protected readonly isOneDay: Signal<boolean> = computed(
    (): boolean => this.fromDay() === this.toDay(),
  );
  protected readonly isTooLong: Signal<boolean> = computed(
    (): boolean => daysBetween(this.fromDay(), this.toDay()) >= MAX_TIME_OFF_DAYS,
  );
  protected readonly request: Signal<TimeOffRequestDto | null> = computed((): TimeOffRequestDto | null => {
    if (this.isTooLong()) {
      return null;
    }
    return {
      from: this.fromDay(),
      to: this.toDay(),
      startTime: this.isAllDay() ? null : toTimeOfDay(this.startMinutes()),
      endTime: this.isAllDay() ? null : toTimeOfDay(this.endMinutes()),
    };
  });
  protected readonly conflicts: Signal<AdminBookingDto[]> = computed((): AdminBookingDto[] => {
    const request: TimeOffRequestDto | null = this.request();
    const local: AdminBookingDto[] = request === null
      ? []
      : findBookingsInTheWay(
        this.state.bookings(),
        request,
        this.state.timeZone(),
      );
    if (local.length > 0) {
      return local;
    }
    return this.error() === AdminBookingsError.TimeOffConflict ? this.serverConflicts() : [];
  });
  protected readonly canBlock: Signal<boolean> = computed(
    (): boolean => this.request() !== null && this.conflicts().length === 0 && !this.isSubmitting(),
  );
  protected readonly summary: Signal<string> = computed((): string => {
    const first: string = formatLongDate(this.fromDate());
    const hours: string = `${formatMinutes(this.startMinutes())} to ${formatMinutes(this.endMinutes())}`;
    if (this.isOneDay()) {
      return `${first}, ${this.isAllDay() ? 'all day' : hours}`;
    }
    const days: number = daysBetween(this.fromDay(), this.toDay()) + 1;
    return `${days} days, ${first} to ${formatLongDate(this.toDate())}, ${this.isAllDay() ? 'all open hours' : `${hours} each day`}`;
  });

  constructor() {
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
  }

  protected name(booking: AdminBookingDto): string {
    return cleanName(booking.customer?.name ?? 'No customer');
  }

  protected when(booking: AdminBookingDto): string {
    const date: Date = new Date(booking.startAt);
    return date.toLocaleString('en-US', {
      timeZone: this.state.timeZone(),
      weekday: 'short',
      month: 'short',
      day: 'numeric',
      hour: 'numeric',
      minute: '2-digit',
    });
  }

  protected toggleCalendar(field: BlockDateField): void {
    this.openField.set(this.openField() === field ? null : field);
  }

  protected closeCalendar(event: Event): void {
    if (this.openField() !== null) {
      event.stopPropagation();
      this.openField.set(null);
    }
  }

  protected onFrom(date: Date): void {
    const wasOneDay: boolean = this.isOneDay();
    this.fromDate.set(date);
    if (this.toDate() < date) {
      this.toDate.set(date);
    }
    this.checkAllDayForSeveralDays(wasOneDay);
    this.openField.set(null);
    this.clearRefusal();
  }

  protected onTo(date: Date): void {
    const wasOneDay: boolean = this.isOneDay();
    this.toDate.set(date < this.fromDate() ? this.fromDate() : date);
    this.checkAllDayForSeveralDays(wasOneDay);
    this.openField.set(null);
    this.clearRefusal();
  }

  protected onAllDay(isAllDay: boolean): void {
    this.isAllDay.set(isAllDay);
    this.clearRefusal();
  }

  protected onStart(minutes: number): void {
    this.startMinutes.set(minutes);
    if (this.endMinutes() <= minutes) {
      this.endMinutes.set(Math.min(minutes + this.slotMinutes(), this.bounds().end));
    }
    this.clearRefusal();
  }

  protected onEnd(minutes: number): void {
    this.endMinutes.set(minutes);
    this.clearRefusal();
  }

  protected block(): void {
    const request: TimeOffRequestDto | null = this.request();
    if (request !== null && this.canBlock()) {
      this.store.dispatch(AdminBookingsActions.AdminTimeOffBlock({ request }));
    }
  }

  private checkAllDayForSeveralDays(wasOneDay: boolean): void {
    if (wasOneDay && !this.isOneDay()) {
      this.isAllDay.set(true);
    }
  }

  private clearRefusal(): void {
    if (this.error() !== null) {
      this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
    }
  }

  private toChoices(minutes: number[]): TimeChoice[] {
    return minutes.map((value: number): TimeChoice => ({
      label: formatMinutes(value),
      value,
    }));
  }
}

import { DestroyRef, Injectable, Signal, WritableSignal, computed, inject, signal } from '@angular/core';
import { Store } from '@ngrx/store';
import { addDays, fromIsoDate, toIsoDate, toIsoDateIn, weekTimeIn } from '../../../../shared/utils/date.utils';
import { AppState } from '../../../../store/app.state';
import { AvailableDay } from '../../../booking/dtos/available-day.dto';
import { DayRange } from '../../../booking/models/day-range.model';
import { ShopOpeningHours } from '../../../shop/models/shop-opening-hours.model';
import { shopFeature } from '../../../shop/state/shop.feature';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { BlockSeed } from '../models/block-seed.model';
import { CalendarPanel } from '../models/calendar-panel.model';
import { CalendarView } from '../models/calendar-view.model';
import { DaySummary } from '../models/day-summary.model';
import { OpenSlot } from '../models/open-slot.model';
import { OpenSlotPick } from '../models/open-slot-pick.model';
import { PickedCustomer } from '../models/picked-customer.model';
import { TimeOffRun } from '../models/time-off-run.model';
import { TimeOffSelection } from '../models/time-off-selection.model';
import { adminBookingsFeature } from '../state/admin-bookings.feature';
import {
  clampDay,
  loadRange,
  monthDays,
  nextOpenDay,
  shiftAnchor,
  toDaySummary,
  weekDays,
} from '../utils/calendar.utils';

const MINUTE_MS: number = 60_000;
const FALLBACK_ZONE: string = 'America/New_York';
const FALLBACK_ADVANCE_DAYS: number = 30;

/**
 * Where the owner is in the calendar: the view, the day, the open time or booking he picked and what the sheet shows.
 * It is the page's own state (it goes with the page), not the store's, because nothing else reads it. The page
 * provides it, so every part of the calendar shares one.
 */
@Injectable()
export class BookingsCalendarState {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  private readonly now: WritableSignal<Date> = signal<Date>(new Date());
  private readonly shopZone: Signal<string | null> = this.store.selectSignal(shopFeature.selectTimeZone);
  private readonly advanceDays: Signal<number> = computed(
    (): number => this.store.selectSignal(shopFeature.selectBookingSettings)()?.maxAdvanceDays ?? FALLBACK_ADVANCE_DAYS,
  );
  private readonly openDays: Signal<AvailableDay[]> = this.store.selectSignal(adminBookingsFeature.selectOpenDays);
  private hasChosenView: boolean = false;

  readonly view: WritableSignal<CalendarView> = signal<CalendarView>(CalendarView.Month);
  readonly anchor: WritableSignal<string> = signal<string>(toIsoDate(new Date()));
  readonly selectedDay: WritableSignal<string | null> = signal<string | null>(null);
  readonly panel: WritableSignal<CalendarPanel> = signal<CalendarPanel>(CalendarPanel.None);
  readonly openSlot: WritableSignal<OpenSlotPick | null> = signal<OpenSlotPick | null>(null);
  readonly detail: WritableSignal<AdminBookingDto | null> = signal<AdminBookingDto | null>(null);
  readonly moving: WritableSignal<AdminBookingDto | null> = signal<AdminBookingDto | null>(null);
  readonly moveTarget: WritableSignal<OpenSlotPick | null> = signal<OpenSlotPick | null>(null);
  readonly blockSeed: WritableSignal<BlockSeed | null> = signal<BlockSeed | null>(null);
  readonly timeOffSelection: WritableSignal<TimeOffSelection | null> = signal<TimeOffSelection | null>(null);
  /** Kept when a booking is refused or the time changes, so the owner never searches again (BR-10). */
  readonly customer: WritableSignal<PickedCustomer | null> = signal<PickedCustomer | null>(null);
  readonly isPhone: WritableSignal<boolean> = signal<boolean>(false);
  /** The bookings made or moved in this visit, drawn green as "booked just now". */
  readonly justBooked: WritableSignal<Set<string>> = signal<Set<string>>(new Set<string>());

  readonly timeZone: Signal<string> = computed((): string => this.shopZone() ?? FALLBACK_ZONE);
  readonly hours: Signal<ShopOpeningHours[]> = this.store.selectSignal(shopFeature.selectOpeningHours);
  readonly bookings: Signal<AdminBookingDto[]> = this.store.selectSignal(adminBookingsFeature.selectBookings);
  readonly today: Signal<string> = computed((): string => toIsoDateIn(this.timeZone(), this.now()));
  readonly lastDay: Signal<string> = computed(
    (): string => toIsoDate(addDays(fromIsoDate(this.today()), this.advanceDays())),
  );
  readonly nowMinutes: Signal<number> = computed((): number => weekTimeIn(this.timeZone(), this.now()).minutes);
  readonly dayRange: Signal<DayRange> = computed((): DayRange => loadRange(this.view(), this.anchor()));

  /** A sheet is open: Book only outside the month list, which takes the booking form inline on a wide screen. */
  readonly hasSheet: Signal<boolean> = computed((): boolean => {
    const panel: CalendarPanel = this.panel();
    if (panel === CalendarPanel.Book) {
      return this.view() !== CalendarView.Month || this.isPhone();
    }
    return panel !== CalendarPanel.None;
  });

  /** Every day of the loaded range, with its bookings and open times on the shop's clock. */
  readonly summaries: Signal<Map<string, DaySummary>> = computed((): Map<string, DaySummary> => {
    const days: string[] = this.view() === CalendarView.Month ? monthDays(this.anchor()) : weekDays(this.anchor());
    return new Map(days.map((day: string): [string, DaySummary] => [
      day,
      toDaySummary(
        day,
        this.bookings(),
        this.openDays(),
        this.hours(),
        this.timeZone(),
      ),
    ]));
  });

  constructor() {
    const timer: ReturnType<typeof setInterval> = setInterval((): void => {
      this.now.set(new Date());
    }, MINUTE_MS);
    inject(DestroyRef).onDestroy((): void => {
      clearInterval(timer);
    });
  }

  markJustBooked(id: string): void {
    this.justBooked.update((ids: Set<string>): Set<string> => new Set<string>(ids).add(id));
  }

  summaryOf(day: string): DaySummary {
    return this.summaries().get(day) ?? toDaySummary(
      day,
      [],
      [],
      this.hours(),
      this.timeZone(),
    );
  }

  /** Phones start on the whole week and wide screens on the month, until the owner picks a view himself. */
  applyDefaultView(isPhone: boolean): void {
    this.isPhone.set(isPhone);
    if (!this.hasChosenView) {
      this.view.set(isPhone ? CalendarView.Week : CalendarView.Month);
    }
  }

  setView(view: CalendarView): void {
    this.hasChosenView = true;
    this.view.set(view);
    if (view === CalendarView.Month && this.selectedDay() === null) {
      this.selectedDay.set(this.anchor());
    }
  }

  /** Jumps to a day: the first of its month in Month view, the day itself elsewhere, never outside today and the booking window. */
  goTo(day: string): void {
    const clamped: string = clampDay(
      day,
      this.today(),
      this.lastDay(),
    );
    this.anchor.set(clamped);
    this.selectedDay.set(clamped);
    this.closePanel();
  }

  shift(direction: -1 | 1): void {
    const next: string = shiftAnchor(
      this.view(),
      this.anchor(),
      direction,
    );
    this.anchor.set(clampDay(
      next,
      this.today(),
      this.lastDay(),
    ));
    if (this.view() === CalendarView.Month) {
      this.selectedDay.set(null);
      this.closePanel();
    }
  }

  isPreviousDisabled(): boolean {
    return shiftAnchor(
      this.view(),
      this.anchor(),
      -1,
    ) < this.firstReachable();
  }

  isNextDisabled(): boolean {
    return shiftAnchor(
      this.view(),
      this.anchor(),
      1,
    ) > this.lastDay();
  }

  openDay(day: string): void {
    this.hasChosenView = true;
    this.view.set(CalendarView.Day);
    this.anchor.set(day);
    this.closePanel();
  }

  pickMonthDay(day: string): void {
    this.selectedDay.set(day);
    this.anchor.set(day);
    this.closePanel();
  }

  nextOpenTime(openDays: readonly AvailableDay[]): string | null {
    return nextOpenDay(openDays, this.today());
  }

  pickOpen(day: string, slot: OpenSlot): void {
    const pick: OpenSlotPick = {
      day,
      startAt: slot.startAt,
      minutes: slot.minutes,
    };
    this.selectedDay.set(day);
    if (this.moving() !== null) {
      this.moveTarget.set(pick);
      this.panel.set(CalendarPanel.Move);
      return;
    }
    if (this.isOpenSlotPicked(pick) && this.view() === CalendarView.Month && !this.isPhone()) {
      this.closePanel();
      return;
    }
    this.detail.set(null);
    this.openSlot.set(pick);
    this.panel.set(CalendarPanel.Book);
  }

  isOpenSlotPicked(pick: OpenSlotPick): boolean {
    const picked: OpenSlotPick | null = this.openSlot();
    return this.panel() === CalendarPanel.Book && picked?.startAt === pick.startAt;
  }

  see(booking: AdminBookingDto): void {
    if (this.moving() !== null) {
      return;
    }
    this.openSlot.set(null);
    this.detail.set(booking);
    this.panel.set(CalendarPanel.Details);
  }

  startMove(): void {
    this.moving.set(this.detail());
    this.detail.set(null);
    this.moveTarget.set(null);
    this.panel.set(CalendarPanel.None);
  }

  /** Back from the move confirmation to choosing a time, with the move still going. */
  chooseAnotherMoveTime(): void {
    this.moveTarget.set(null);
    this.panel.set(CalendarPanel.None);
  }

  endMove(): void {
    this.moving.set(null);
    this.moveTarget.set(null);
    this.panel.set(CalendarPanel.None);
  }

  /** Opens the Block time sheet from the toolbar, for whole days starting at the picked day. */
  showBlockTime(): void {
    this.closePanel();
    this.blockSeed.set({
      day: this.selectedDay() ?? this.anchor(),
      minutes: null,
    });
    this.panel.set(CalendarPanel.BlockTime);
  }

  /** Switches the sheet from booking the picked open time to blocking it. */
  blockPickedTime(): void {
    const pick: OpenSlotPick | null = this.openSlot();
    if (pick === null) {
      return;
    }
    this.blockSeed.set({
      day: pick.day,
      minutes: pick.minutes,
    });
    this.panel.set(CalendarPanel.BlockTime);
  }

  bookPickedTime(): void {
    this.blockSeed.set(null);
    this.panel.set(CalendarPanel.Book);
  }

  seeTimeOff(day: string, run: TimeOffRun): void {
    if (this.moving() !== null) {
      return;
    }
    this.openSlot.set(null);
    this.detail.set(null);
    this.timeOffSelection.set({ day, run });
    this.panel.set(CalendarPanel.TimeOff);
  }

  showTimeOffResult(): void {
    this.timeOffSelection.set(null);
    this.blockSeed.set(null);
    this.panel.set(CalendarPanel.TimeOffResult);
  }

  showLinkCalendar(): void {
    const isOpen: boolean = this.panel() === CalendarPanel.LinkCalendar;
    this.closePanel();
    this.panel.set(isOpen ? CalendarPanel.None : CalendarPanel.LinkCalendar);
  }

  showResult(): void {
    this.detail.set(null);
    this.moving.set(null);
    this.moveTarget.set(null);
    this.panel.set(CalendarPanel.Result);
  }

  closePanel(): void {
    if (this.moving() !== null && this.panel() !== CalendarPanel.Result) {
      this.moveTarget.set(null);
    } else {
      this.moving.set(null);
    }
    this.panel.set(CalendarPanel.None);
    this.openSlot.set(null);
    this.detail.set(null);
    this.blockSeed.set(null);
    this.timeOffSelection.set(null);
  }

  private firstReachable(): string {
    return this.view() === CalendarView.Month ? `${this.today().slice(0, 7)}-01` : this.today();
  }
}

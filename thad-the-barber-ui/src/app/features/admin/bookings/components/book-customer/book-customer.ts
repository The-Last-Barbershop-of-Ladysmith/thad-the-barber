import {
  ChangeDetectionStrategy,
  Component,
  Signal,
  WritableSignal,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { Observable, catchError, debounceTime, distinctUntilChanged, map, of, switchMap } from 'rxjs';
import { formatLongDate, formatMinutes, fromIsoDate } from '../../../../../shared/utils/date.utils';
import { AppState } from '../../../../../store/app.state';
import { shopFeature } from '../../../../shop/state/shop.feature';
import { CalendarPanel } from '../../models/calendar-panel.model';
import { AdminBookingRequestDto } from '../../dtos/admin-booking-request.dto';
import { AdminBookingDto } from '../../dtos/admin-booking.dto';
import { AdminCustomerDto } from '../../dtos/admin-customer.dto';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { CalendarView } from '../../models/calendar-view.model';
import { SlotMode } from '../slot-mode/slot-mode';
import { OpenSlotPick } from '../../models/open-slot-pick.model';
import { PickedCustomer } from '../../models/picked-customer.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import { AdminBookingsService } from '../../services/admin-bookings.service';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';
import {
  cleanName,
  displayPhone,
  findByPhone,
  initialOf,
  isNameValid,
  isPartialPhone,
  tenDigits,
  toNewCustomer,
  toPickedCustomer,
} from '../../utils/customer.utils';

const SEARCH_DELAY_MS: number = 250;
const DEFAULT_SLOT_MINUTES: number = 30;

/** Finds a customer by name or phone (or adds one) and books the picked open time for them. */
@Component({
  selector: 'app-book-customer',
  imports: [
    FormsModule,
    ButtonModule,
    CheckboxModule,
    InputTextModule,
    SlotMode,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './book-customer.html',
})
export class BookCustomer {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  private readonly service: AdminBookingsService = inject(AdminBookingsService);
  private idempotencyKey: string | null = null;

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly query: WritableSignal<string> = signal<string>('');
  protected readonly isAdding: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly newName: WritableSignal<string> = signal<string>('');
  protected readonly newPhone: WritableSignal<string> = signal<string>('');
  protected readonly hasTextConsent: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly isSubmitting: Signal<boolean> = this.store.selectSignal(adminBookingsFeature.selectIsSubmitting);
  protected readonly error: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectSubmitError);
  protected readonly booked: Signal<AdminBookingDto | null> = this.store.selectSignal(adminBookingsFeature.selectBooked);
  protected readonly errors: typeof AdminBookingsError = AdminBookingsError;

  /** What the search found; never kept beyond this box. */
  protected readonly results: Signal<AdminCustomerDto[]> = toSignal(
    toObservable(this.query).pipe(
      map((text: string): string => text.trim()),
      debounceTime(SEARCH_DELAY_MS),
      distinctUntilChanged(),
      switchMap((text: string): Observable<AdminCustomerDto[]> => {
        if (text === '') {
          return of([]);
        }
        return this.service.searchCustomers(text).pipe(
          catchError((): Observable<AdminCustomerDto[]> => of([])),
        );
      }),
    ),
    { initialValue: [] },
  );

  protected readonly slotMinutes: Signal<number> = computed(
    (): number => this.store.selectSignal(shopFeature.selectBookingSettings)()?.slotMinutes ?? DEFAULT_SLOT_MINUTES,
  );
  protected readonly isPartial: Signal<boolean> = computed((): boolean => isPartialPhone(this.query()));
  protected readonly isNameInvalid: Signal<boolean> = computed(
    (): boolean => this.newName() !== '' && !isNameValid(this.newName()),
  );
  protected readonly isPhoneInvalid: Signal<boolean> = computed(
    (): boolean => this.newPhone() !== '' && tenDigits(this.newPhone()) === null,
  );
  protected readonly newCustomer: Signal<PickedCustomer | null> = computed(
    (): PickedCustomer | null => toNewCustomer(this.newName(), this.newPhone()),
  );
  protected readonly duplicate: Signal<AdminCustomerDto | null> = computed((): AdminCustomerDto | null => {
    const customer: PickedCustomer | null = this.newCustomer();
    return customer === null ? null : findByPhone(this.results(), customer.phone);
  });
  protected readonly isReady: Signal<boolean> = computed(
    (): boolean => this.state.customer() !== null && this.state.openSlot() !== null && !this.isSubmitting(),
  );
  protected readonly slotLabel: Signal<string> = computed((): string => {
    const pick: OpenSlotPick | null = this.state.openSlot();
    if (pick === null) {
      return '';
    }
    return `${formatMinutes(pick.minutes)} to ${formatMinutes(pick.minutes + this.slotMinutes())}, shop time`;
  });

  constructor() {
    effect((): void => {
      this.state.openSlot();
      this.state.customer();
      untracked((): void => {
        this.idempotencyKey = null;
      });
    });
    effect((): void => {
      if (this.booked() !== null) {
        untracked((): void => {
          this.state.customer.set(null);
        });
      }
    });
  }

  protected longDay(day: string): string {
    return formatLongDate(fromIsoDate(day));
  }

  protected initial(name: string): string {
    return initialOf(name);
  }

  protected phone(phone: string | null): string {
    return displayPhone(phone);
  }

  protected name(name: string): string {
    return cleanName(name);
  }

  protected onQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected onNewName(event: Event): void {
    this.newName.set((event.target as HTMLInputElement).value);
  }

  protected onNewPhone(event: Event): void {
    this.newPhone.set((event.target as HTMLInputElement).value);
  }

  protected pick(customer: AdminCustomerDto): void {
    this.state.customer.set(toPickedCustomer(customer));
    this.isAdding.set(false);
  }

  protected clear(): void {
    this.state.customer.set(null);
    this.query.set('');
  }

  protected startAdding(): void {
    const text: string = this.query().trim();
    this.isAdding.set(true);
    this.newName.set(/[a-z]/i.test(text) ? cleanName(text) : '');
    this.newPhone.set(/[a-z]/i.test(text) ? '' : text);
  }

  protected useNew(): void {
    const customer: PickedCustomer | null = this.newCustomer();
    if (customer !== null) {
      this.state.customer.set(customer);
      this.isAdding.set(false);
    }
  }

  protected book(): void {
    const customer: PickedCustomer | null = this.state.customer();
    const pick: OpenSlotPick | null = this.state.openSlot();
    if (customer === null || pick === null || this.isSubmitting()) {
      return;
    }
    this.idempotencyKey ??= crypto.randomUUID();
    const request: AdminBookingRequestDto = {
      startAt: pick.startAt,
      idempotencyKey: this.idempotencyKey,
      hasTextConsent: this.hasTextConsent(),
    };
    if (customer.id === null) {
      request.newCustomer = {
        name: customer.name,
        phone: customer.phone ?? '',
      };
    } else {
      request.customerId = customer.id;
    }
    this.store.dispatch(AdminBookingsActions.AdminBookingCreate({ request }));
  }

  protected bookAnother(): void {
    this.hasTextConsent.set(false);
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
    this.state.openSlot.set(null);
    this.state.panel.set(CalendarPanel.Book);
  }

  protected close(): void {
    this.hasTextConsent.set(false);
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
    this.state.closePanel();
  }

  /** After a refused time the owner picks another on the calendar; the customer stays picked and the error clears. */
  protected pickAnotherTime(): void {
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
    this.state.openSlot.set(null);
    if (this.state.view() !== CalendarView.Month || this.state.isPhone()) {
      this.state.closePanel();
    }
  }
}

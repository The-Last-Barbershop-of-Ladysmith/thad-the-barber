import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  OnInit,
  Signal,
  afterNextRender,
  effect,
  inject,
  viewChild,
} from '@angular/core';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { AppState } from '../../../../../store/app.state';
import { AdminPageHeader } from '../../../components/admin-page-header/admin-page-header';
import { CalendarSheetStyles } from '../../components/calendar-sheet-styles/calendar-sheet-styles';
import { CalendarSheet } from '../../components/calendar-sheet/calendar-sheet';
import { CalendarStyles } from '../../components/calendar-styles/calendar-styles';
import { CalendarToolbar } from '../../components/calendar-toolbar/calendar-toolbar';
import { MonthView } from '../../components/month-view/month-view';
import { MoveBar } from '../../components/move-bar/move-bar';
import { TimeGrid } from '../../components/time-grid/time-grid';
import { PHONE_BREAKPOINT_PX } from '../../config/bookings-paths';
import { AdminBookingsError } from '../../models/admin-bookings-error.model';
import { CalendarView } from '../../models/calendar-view.model';
import { BookingsCalendarState } from '../../services/bookings-calendar.state';
import * as AdminBookingsActions from '../../state/admin-bookings.actions';
import { adminBookingsFeature } from '../../state/admin-bookings.feature';

/** The owner's overview of every booking, and where he books: a Day, Week or Month calendar of the shop's own hours. */
@Component({
  selector: 'app-bookings-calendar',
  imports: [
    AdminPageHeader,
    ButtonModule,
    CalendarSheet,
    CalendarSheetStyles,
    CalendarStyles,
    CalendarToolbar,
    MonthView,
    MoveBar,
    TimeGrid,
  ],
  providers: [BookingsCalendarState],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './bookings-calendar.html',
  styleUrl: './bookings-calendar.scss',
})
export class BookingsCalendar implements OnInit {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  private readonly app: Signal<ElementRef<HTMLElement> | undefined> = viewChild<ElementRef<HTMLElement>>('app');

  protected readonly state: BookingsCalendarState = inject(BookingsCalendarState);
  protected readonly views: typeof CalendarView = CalendarView;
  protected readonly isFirstLoad: Signal<boolean> = this.store.selectSignal(adminBookingsFeature.selectIsFirstLoad);
  protected readonly loadError: Signal<AdminBookingsError | null> = this.store.selectSignal(adminBookingsFeature.selectLoadError);
  private readonly destroyRef: DestroyRef = inject(DestroyRef);

  constructor() {
    // Whatever the calendar shows is read from Square again when the days it needs change.
    effect((): void => {
      this.store.dispatch(AdminBookingsActions.AdminBookingsRequest({ dayRange: this.state.dayRange() }));
    });
    afterNextRender((): void => {
      const element: HTMLElement | undefined = this.app()?.nativeElement;
      if (element === undefined) {
        return;
      }
      const observer: ResizeObserver = new ResizeObserver((): void => {
        this.state.applyDefaultView(element.getBoundingClientRect().width < PHONE_BREAKPOINT_PX);
      });
      observer.observe(element);
      this.destroyRef.onDestroy((): void => {
        observer.disconnect();
      });
    });
  }

  protected retry(): void {
    this.store.dispatch(AdminBookingsActions.AdminBookingsRequest({ dayRange: this.state.dayRange() }));
  }

  ngOnInit(): void {
    this.store.dispatch(AdminBookingsActions.AdminBookingsSubmitReset());
  }
}

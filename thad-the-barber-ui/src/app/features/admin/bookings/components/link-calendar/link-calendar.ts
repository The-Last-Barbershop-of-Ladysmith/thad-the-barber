import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  Signal,
  WritableSignal,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectButtonModule } from 'primeng/selectbutton';
import { AdminCalendarDto } from '../../dtos/admin-calendar.dto';
import { LinkCalendarTab } from '../../models/link-calendar-tab.model';
import { AdminCalendarService } from '../../services/admin-calendar.service';

const EMAIL_PATTERN: RegExp = /^\S+@\S+\.\S+$/;

/** How the owner sees every booking in his own calendar app (#362): share the shop's calendar, or add the shop's account. */
@Component({
  selector: 'app-link-calendar',
  imports: [
    FormsModule,
    ButtonModule,
    InputTextModule,
    SelectButtonModule,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './link-calendar.html',
})
export class LinkCalendar implements OnInit {
  private readonly service: AdminCalendarService = inject(AdminCalendarService);

  protected readonly tabs: { label: string; value: LinkCalendarTab; }[] = [
    {
      label: 'Google',
      value: LinkCalendarTab.Google,
    },
    {
      label: 'iPhone / Apple',
      value: LinkCalendarTab.Apple,
    },
  ];
  protected readonly tab: WritableSignal<LinkCalendarTab> = signal<LinkCalendarTab>(LinkCalendarTab.Google);
  protected readonly email: WritableSignal<string> = signal<string>('');
  /** `undefined` while loading, `null` when the shop's calendar isn't set up. */
  protected readonly calendar: WritableSignal<AdminCalendarDto | null | undefined> = signal<AdminCalendarDto | null | undefined>(undefined);
  protected readonly isSharing: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly isShared: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly isShareFailed: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly isCopied: WritableSignal<boolean> = signal<boolean>(false);
  protected readonly isEmailValid: Signal<boolean> = computed((): boolean => EMAIL_PATTERN.test(this.email()));
  protected readonly googleTab: LinkCalendarTab = LinkCalendarTab.Google;

  ngOnInit(): void {
    this.service.get().subscribe({
      next: (calendar: AdminCalendarDto): void => {
        this.calendar.set(calendar);
      },
      error: (): void => {
        this.calendar.set(null);
      },
    });
  }

  protected onTab(tab: LinkCalendarTab | null): void {
    if (tab !== null) {
      this.tab.set(tab);
      this.isCopied.set(false);
    }
  }

  protected onEmail(event: Event): void {
    this.email.set((event.target as HTMLInputElement).value);
    this.isShared.set(false);
    this.isShareFailed.set(false);
  }

  protected share(): void {
    this.isSharing.set(true);
    this.isShareFailed.set(false);
    this.service.share({ email: this.email().trim() }).subscribe({
      next: (): void => {
        this.isSharing.set(false);
        this.isShared.set(true);
      },
      error: (): void => {
        this.isSharing.set(false);
        this.isShareFailed.set(true);
      },
    });
  }

  protected async copy(account: string): Promise<void> {
    await navigator.clipboard.writeText(account);
    this.isCopied.set(true);
  }
}

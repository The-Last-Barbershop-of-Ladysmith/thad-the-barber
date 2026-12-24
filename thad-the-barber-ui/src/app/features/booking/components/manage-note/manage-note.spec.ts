import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideStore } from '@ngrx/store';
import { MessageService, ToastMessageOptions } from 'primeng/api';
import { Observable, Subject } from 'rxjs';
import { ProblemCode } from '../../../../shared/models/problem-code.model';
import { ManagedBooking } from '../../dtos/managed-booking.dto';
import { NoteRequest } from '../../dtos/note-request.dto';
import { shopFeature } from '../../../shop/state/shop.feature';
import { BookingService } from '../../services/booking.service';
import { ManageNote } from './manage-note';

const editable: ManagedBooking = {
  id: 'made-up-booking',
  startAt: '2030-01-02T15:00:00Z',
  isCancelled: false,
  canChange: true,
  name: 'Åsa Nilsen-Søn',
  phone: '+15550100164',
  note: 'Left side shorter.',
  canEditNote: true,
};

describe(
  'ManageNote',
  (): void => {
    let fixture: ComponentFixture<ManageNote>;
    let sent: NoteRequest[];
    let responses: Subject<ManagedBooking>[];
    let saved: ManagedBooking[];
    let changedCount: number;
    let toasts: ToastMessageOptions[];

    function updateNote(
      _id: string,
      _manageToken: string,
      request: NoteRequest,
    ): Observable<ManagedBooking> {
      const response: Subject<ManagedBooking> = new Subject<ManagedBooking>();
      sent.push(request);
      responses.push(response);
      return response;
    }

    function open(booking: ManagedBooking): void {
      TestBed.configureTestingModule({
        providers: [
          provideRouter([]),
          provideStore({ [shopFeature.name]: shopFeature.reducer }),
          { provide: BookingService, useValue: { updateNote } },
          {
            provide: MessageService,
            useValue: {
              add: (toast: ToastMessageOptions): void => {
                toasts.push(toast);
              },
            },
          },
        ],
      });
      fixture = TestBed.createComponent(ManageNote);
      fixture.componentRef.setInput('bookingId', booking.id);
      fixture.componentRef.setInput('manageToken', 'made-up-token');
      fixture.componentRef.setInput('booking', booking);
      fixture.componentInstance.saved.subscribe((managedBooking: ManagedBooking): void => {
        saved.push(managedBooking);
      });
      fixture.componentInstance.changed.subscribe((): void => {
        changedCount++;
      });
      fixture.detectChanges();
    }

    function byTestId(testId: string): HTMLElement | null {
      return (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${testId}"]`);
    }

    function click(testId: string): void {
      byTestId(testId)?.click();
      fixture.detectChanges();
    }

    function typeNote(text: string): void {
      const input: HTMLTextAreaElement = byTestId('note-input') as HTMLTextAreaElement;
      input.value = text;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    }

    beforeEach((): void => {
      sent = [];
      responses = [];
      saved = [];
      changedCount = 0;
      toasts = [];
    });

    it(
      'shows the note as written, with a way to edit it while the booking can change',
      (): void => {
        open(editable);

        expect(byTestId('note-text')?.textContent).toBe('Left side shorter.');
        expect(byTestId('edit-note')?.textContent.trim()).toBe('Edit note');
      },
    );

    it(
      'offers to add a note when there is none, and shows nothing to edit once it cannot change',
      (): void => {
        open({ ...editable, note: null });
        expect(byTestId('note-text')).toBeNull();
        expect(byTestId('edit-note')?.textContent.trim()).toBe('Add a note');

        TestBed.resetTestingModule();
        open({ ...editable, canEditNote: false });
        expect(byTestId('note-text')?.textContent).toBe('Left side shorter.');
        expect(byTestId('edit-note')).toBeNull();
      },
    );

    it(
      'saves the trimmed note, shuts the editor and hands the booking to the page',
      (): void => {
        open(editable);
        click('edit-note');
        expect((byTestId('note-input') as HTMLTextAreaElement).value).toBe('Left side shorter.');

        typeNote('  Quiet please  ');
        click('save-note');
        expect(sent).toEqual([{ note: 'Quiet please' }]);
        expect(byTestId('save-note')?.hasAttribute('disabled')).toBe(true);
        expect((byTestId('note-input') as HTMLTextAreaElement).disabled).toBe(true);

        responses[0]?.next({ ...editable, note: 'Quiet please' });
        fixture.detectChanges();

        expect(saved.map((booking: ManagedBooking): string | null => booking.note)).toEqual(['Quiet please']);
        expect(byTestId('note-input')).toBeNull();
        expect(toasts.map((toast: ToastMessageOptions): string | undefined => toast.summary)).toEqual(['Note saved']);
      },
    );

    it(
      'cancelling an edit keeps the saved note and sends nothing',
      (): void => {
        open(editable);
        click('edit-note');
        typeNote('Something else');

        click('cancel-note');

        expect(sent).toEqual([]);
        expect(byTestId('note-text')?.textContent).toBe('Left side shorter.');
      },
    );

    it(
      'keeps the editor open with a retry notice when the save fails',
      (): void => {
        open(editable);
        click('edit-note');
        typeNote('Quiet please');
        click('save-note');

        responses[0]?.error(new HttpErrorResponse({ status: 503 }));
        fixture.detectChanges();

        expect(byTestId('note-notice')).not.toBeNull();
        expect((byTestId('note-input') as HTMLTextAreaElement).value).toBe('Quiet please');
        expect(saved).toEqual([]);
      },
    );

    it(
      'tells the page to reload when the booking started or was cancelled meanwhile',
      (): void => {
        open(editable);
        click('edit-note');
        typeNote('Quiet please');
        click('save-note');

        responses[0]?.error(
          new HttpErrorResponse({
            status: 409,
            error: { code: ProblemCode.BookingStarted },
          }),
        );
        fixture.detectChanges();

        expect(changedCount).toBe(1);
        expect(byTestId('note-notice')).toBeNull();
      },
    );
  },
);

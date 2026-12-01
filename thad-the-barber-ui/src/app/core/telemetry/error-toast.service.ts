import { ErrorHandler, Injectable, Injector, inject } from '@angular/core';
import { Store } from '@ngrx/store';
import { MessageService } from 'primeng/api';
import { shopFeature } from '../../features/shop/state/shop.feature';
import { PhoneLinks } from '../../shared/models/phone-links.model';
import { AppState } from '../../store/app.state';
import { ExceptionReporter } from './exception-reporter';
import { isCrossOriginScriptError } from './is-cross-origin-script-error';

/**
 * The app's `ErrorHandler`: logs an uncaught error to the console like Angular's own, and shows one friendly error
 * toast, never the error itself. The app's `p-toast` has `preventOpenDuplicates`, so a second error leaves the first
 * (sticky) toast alone. A cross-origin "Script error." gets no toast. Each error also goes to the `ExceptionReporter`.
 */
@Injectable({ providedIn: 'root' })
export class ErrorToastService implements ErrorHandler {
  private readonly messageService: MessageService = inject(MessageService);
  private readonly injector: Injector = inject(Injector);
  private readonly exceptionReporter: ExceptionReporter = inject(ExceptionReporter);
  private readonly consoleHandler: ErrorHandler = new ErrorHandler();

  handleError(error: unknown): void {
    this.consoleHandler.handleError(error);
    const isToastWanted: boolean = !isCrossOriginScriptError(error);
    if (isToastWanted) {
      this.showToast();
    }
    this.exceptionReporter.report?.(error);
  }

  private showToast(): void {
    // The store's devtools inject ErrorHandler, so the store can't be a field here without a circular dependency.
    const phone: PhoneLinks = this.injector.get<Store<AppState>>(Store).selectSignal(shopFeature.selectPhoneLinks)();
    this.messageService.add({
      severity: 'error',
      summary: `Something went wrong. Please try again, or call or text ${phone.display}.`,
      sticky: true,
    });
  }
}

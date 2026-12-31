import { ErrorHandler, inject, Injectable } from '@angular/core';
import { I18n } from '../i18n/i18n';
import { ToastService } from '../ui/toast.service';
import { describe } from './describe';

/**
 * Last line for errors nothing else handled: logs them and tells the user, with the correlation id
 * when the API returned one so support can find the request in the logs.
 */
@Injectable()
export class GlobalErrorHandler implements ErrorHandler {
  private readonly i18n = inject(I18n);
  private readonly toasts = inject(ToastService);

  handleError(error: unknown): void {
    console.error(error);
    this.toasts.error(describe(error, this.i18n.t()));
  }
}

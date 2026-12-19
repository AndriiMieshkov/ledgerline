import { ErrorHandler, inject, Injectable } from '@angular/core';
import { ApiError } from '../http/api-error';
import { ToastService } from '../ui/toast.service';

/**
 * Last line for errors nothing else handled: logs them and tells the user, with the correlation id
 * when the API returned one so support can find the request in the logs.
 */
@Injectable()
export class GlobalErrorHandler implements ErrorHandler {
  private readonly toasts = inject(ToastService);

  handleError(error: unknown): void {
    console.error(error);
    this.toasts.error(describe(error));
  }
}

export function describe(error: unknown): string {
  if (error instanceof ApiError) {
    return error.correlationId ? `${error.title} (ref ${error.correlationId})` : error.title;
  }

  return 'Something went wrong. Please try again.';
}

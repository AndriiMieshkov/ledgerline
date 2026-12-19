import { TestBed } from '@angular/core/testing';
import { ApiError } from '../http/api-error';
import { ToastService } from '../ui/toast.service';
import { GlobalErrorHandler } from './global-error-handler';

describe('GlobalErrorHandler', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [GlobalErrorHandler] });
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
  });

  const handle = (error: unknown) => {
    TestBed.inject(GlobalErrorHandler).handleError(error);
    return TestBed.inject(ToastService).toasts();
  };

  it('tells the user what failed, with the reference for support', () => {
    const [toast] = handle(new ApiError(500, 'server.unexpected', 'An unexpected error occurred.', {}, 'abc123'));

    expect(toast.kind).toBe('error');
    expect(toast.message).toBe('An unexpected error occurred. (ref abc123)');
  });

  it('shows a generic message for unknown errors, never their details', () => {
    const [toast] = handle(new TypeError('Cannot read properties of undefined (reading "x")'));

    expect(toast.message).toBe('Something went wrong. Please try again.');
  });
});

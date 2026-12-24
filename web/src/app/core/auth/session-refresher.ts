import { inject, Injectable } from '@angular/core';
import { catchError, finalize, map, Observable, of, shareReplay, throwError } from 'rxjs';
import { AuthApi } from './auth.api';
import { SessionStore } from './session.store';

/**
 * Single-flight refresh: however many requests fail with 401 at once, only one refresh call goes
 * out and every caller waits for its result. Without this, parallel refreshes would present the
 * same refresh token twice, which the server treats as theft (see docs/security.md).
 */
@Injectable({ providedIn: 'root' })
export class SessionRefresher {
  private readonly authApi = inject(AuthApi);
  private readonly session = inject(SessionStore);
  private inFlight: Observable<boolean> | null = null;

  /**
   * Emits true when a new access token is in the store, false when the session has ended. Any
   * other failure (no network, server restarting) is an error and leaves the session alone.
   */
  refresh(): Observable<boolean> {
    const wasSignedIn = this.session.isSignedIn();
    this.inFlight ??= this.authApi.refresh().pipe(
      map((response) => {
        if (wasSignedIn && !this.session.isSignedIn()) {
          return false; // Signed out while this was in flight; a late token must not undo that.
        }

        this.session.signIn(response);
        return true;
      }),
      catchError((error: unknown) => {
        if (!isRejected(error)) {
          return throwError(() => error);
        }

        this.session.clear();
        return of(false);
      }),
      finalize(() => (this.inFlight = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.inFlight;
  }
}

/** The server refused the refresh token, as opposed to not being able to answer. */
function isRejected(error: unknown): boolean {
  const status = (error as { status?: unknown } | null)?.status;
  return status === 401 || status === 403;
}

import { inject, Injectable } from '@angular/core';
import { catchError, finalize, map, Observable, of, shareReplay, tap } from 'rxjs';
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

  /** Emits true when a new access token is in the store, false when the session has ended. */
  refresh(): Observable<boolean> {
    this.inFlight ??= this.authApi.refresh().pipe(
      tap((response) => this.session.signIn(response)),
      map(() => true),
      catchError(() => {
        this.session.clear();
        return of(false);
      }),
      finalize(() => (this.inFlight = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.inFlight;
  }
}

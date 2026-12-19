import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, finalize, map, Observable, of, tap } from 'rxjs';
import { AuthApi } from './auth.api';
import { SessionStore } from './session.store';

/** What components call to sign in and out; keeps HTTP and store updates in one place. */
@Injectable({ providedIn: 'root' })
export class AuthFacade {
  private readonly authApi = inject(AuthApi);
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);

  signIn(email: string, password: string): Observable<void> {
    return this.authApi.login(email, password).pipe(
      tap((response) => this.session.signIn(response)),
      map(() => undefined),
    );
  }

  /** Clears the session locally even when the server cannot be reached. */
  signOut(): Observable<void> {
    return this.authApi.logout().pipe(
      catchError(() => of(undefined)),
      finalize(() => {
        this.session.clear();
        void this.router.navigate(['/login']);
      }),
    );
  }
}

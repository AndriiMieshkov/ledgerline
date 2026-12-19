import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { SessionRefresher } from './session-refresher';
import { SessionStore } from './session.store';

export const CSRF_HEADER = 'X-Ledgerline-Csrf';
const AUTH_PATH = '/api/v1/auth/';

/** Marks a request already retried after a refresh, so a second 401 cannot loop. */
const RETRIED = new HttpContextToken<boolean>(() => false);

/**
 * Attaches the access token to API calls; on a 401 runs one shared refresh and retries the
 * original request once. Auth endpoints get the CSRF header and the cookie instead.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.includes('/api/')) {
    return next(request);
  }

  if (request.url.includes(AUTH_PATH)) {
    return next(request.clone({ withCredentials: true, setHeaders: { [CSRF_HEADER]: '1' } }));
  }

  const session = inject(SessionStore);
  const refresher = inject(SessionRefresher);
  const router = inject(Router);

  return next(withToken(request, session.accessToken())).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || request.context.get(RETRIED)) {
        return throwError(() => error);
      }

      return refresher.refresh().pipe(
        switchMap((refreshed) => {
          if (!refreshed) {
            void router.navigate(['/login'], { queryParams: { returnUrl: router.url } });
            return throwError(() => error);
          }

          const retry = request.clone({ context: request.context.set(RETRIED, true) });
          return next(withToken(retry, session.accessToken()));
        }),
      );
    }),
  );
};

function withToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
}

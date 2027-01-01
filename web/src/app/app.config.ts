import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  DOCUMENT,
  ErrorHandler,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, TitleStrategy, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { catchError, firstValueFrom, of } from 'rxjs';
import { routes } from './app.routes';
import { provideApiConfiguration } from './core/api/generated/api-configuration';
import { authInterceptor } from './core/auth/auth.interceptor';
import { SessionRefresher } from './core/auth/session-refresher';
import { GlobalErrorHandler } from './core/errors/global-error-handler';
import { TranslatedTitle } from './core/i18n/page-title';
import { fetchPage } from './core/routing/fetch-page';
import { problemInterceptor } from './core/http/problem.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: ErrorHandler, useClass: GlobalErrorHandler },
    // A new page starts at its top; going back returns to where the reader was.
    provideRouter(routes, withComponentInputBinding(), withInMemoryScrolling({ scrollPositionRestoration: 'enabled' })),
    { provide: TitleStrategy, useExisting: TranslatedTitle },
    // Chain of Responsibility. Requests pass left to right, responses right to left: the auth
    // interceptor sees a raw 401 (to refresh and retry) before the problem interceptor maps errors.
    provideHttpClient(withFetch(), withInterceptors([problemInterceptor, authInterceptor])),
    // Same origin: nginx (Compose) or the dev-server proxy forwards /api to the API.
    provideApiConfiguration(''),
    // After a reload the access token is gone; the refresh cookie restores the session if it is still valid.
    // If the server cannot be reached the app still starts, signed out.
    provideAppInitializer(() => {
      fetchPage(routes, inject(DOCUMENT).location.pathname);
      return firstValueFrom(
        inject(SessionRefresher)
          .refresh()
          .pipe(catchError(() => of(false))),
      );
    }),
  ],
};

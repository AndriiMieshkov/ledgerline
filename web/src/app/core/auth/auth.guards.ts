import { inject } from '@angular/core';
import { CanMatchFn, Router, UrlSegment } from '@angular/router';
import { SessionStore } from './session.store';

/** Only signed-in users; others go to sign-in and come back afterwards. */
export const signedInGuard: CanMatchFn = (_route, segments: UrlSegment[]) => {
  const session = inject(SessionStore);
  if (session.isSignedIn()) {
    return true;
  }

  const returnUrl = '/' + segments.map((s) => s.path).join('/');
  return inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl } });
};

/** Roles from route data: `data: { roles: ['trader'] }`. The API enforces the same rule. */
export const roleGuard: CanMatchFn = (route) => {
  const roles = (route.data?.['roles'] as readonly string[] | undefined) ?? [];
  return inject(SessionStore).hasAnyRole(roles) || inject(Router).createUrlTree(['/forbidden']);
};

/** The sign-in page is for signed-out users only. */
export const signedOutGuard: CanMatchFn = () =>
  !inject(SessionStore).isSignedIn() || inject(Router).createUrlTree(['/']);

/** Accepts only in-app paths, so `?returnUrl=https://evil.example` cannot redirect off the site. */
export function safeReturnUrl(value: string | null | undefined): string {
  return value && value.startsWith('/') && !value.startsWith('//') && !value.startsWith('/\\') ? value : '/';
}

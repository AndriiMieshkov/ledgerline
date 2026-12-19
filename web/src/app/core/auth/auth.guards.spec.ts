import { TestBed } from '@angular/core/testing';
import { CanMatchFn, Route, Router, UrlSegment, UrlTree, provideRouter } from '@angular/router';
import { roleGuard, safeReturnUrl, signedInGuard, signedOutGuard } from './auth.guards';
import { SessionStore } from './session.store';
import { tokenResponse } from './testing';

describe('route guards', () => {
  let router: Router;
  let session: InstanceType<typeof SessionStore>;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    router = TestBed.inject(Router);
    session = TestBed.inject(SessionStore);
  });

  const snapshot = {} as Parameters<CanMatchFn>[2];

  const run = (guard: CanMatchFn, route: Route = {}, path = 'trade') =>
    TestBed.runInInjectionContext(() => guard(route, [new UrlSegment(path, {})], snapshot));

  const url = (result: unknown) => router.serializeUrl(result as UrlTree);

  it('sends signed-out users to sign in with a return url', () => {
    expect(url(run(signedInGuard))).toBe('/login?returnUrl=%2Ftrade');
  });

  it('lets signed-in users through', () => {
    session.signIn(tokenResponse('t'));

    expect(run(signedInGuard)).toBe(true);
  });

  it('sends a viewer away from a trader-only route', () => {
    session.signIn(tokenResponse('t', ['viewer']));

    expect(url(run(roleGuard, { data: { roles: ['trader'] } }))).toBe('/forbidden');
  });

  it('lets a trader into a trader-only route', () => {
    session.signIn(tokenResponse('t', ['trader']));

    expect(run(roleGuard, { data: { roles: ['trader'] } })).toBe(true);
  });

  it('sends signed-in users away from the sign-in page', () => {
    session.signIn(tokenResponse('t'));

    expect(url(run(signedOutGuard, {}, 'login'))).toBe('/');
  });

  it.each([
    ['/trade', '/trade'],
    ['/portfolios?x=1', '/portfolios?x=1'],
    ['https://evil.example', '/'],
    ['//evil.example', '/'],
    ['/\\evil.example', '/'],
    [null, '/'],
  ])('accepts only in-app return urls: %s', (input, expected) => {
    expect(safeReturnUrl(input)).toBe(expected);
  });
});

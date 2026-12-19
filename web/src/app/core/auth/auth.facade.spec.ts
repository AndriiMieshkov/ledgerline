import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthFacade } from './auth.facade';
import { authInterceptor } from './auth.interceptor';
import { SessionStore } from './session.store';
import { tokenResponse } from './testing';

describe('AuthFacade', () => {
  let backend: HttpTestingController;
  let session: InstanceType<typeof SessionStore>;
  let facade: AuthFacade;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(), provideRouter([])],
    });
    backend = TestBed.inject(HttpTestingController);
    session = TestBed.inject(SessionStore);
    facade = TestBed.inject(AuthFacade);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => backend.verify());

  it('stores the session after signing in', () => {
    facade.signIn('trader@demo.ledgerline.dev', 'secret').subscribe();

    backend.expectOne('/api/v1/auth/login').flush(tokenResponse('fresh', ['trader']));

    expect(session.isSignedIn()).toBe(true);
    expect(session.accessToken()).toBe('fresh');
    expect(session.roles()).toEqual(['trader']);
  });

  it('clears the store on sign-out', () => {
    session.signIn(tokenResponse('t'));
    facade.signOut().subscribe();

    backend.expectOne('/api/v1/auth/logout').flush(null, { status: 204, statusText: 'No Content' });

    expect(session.isSignedIn()).toBe(false);
    expect(session.accessToken()).toBeNull();
  });

  it('clears the store on sign-out even when the server cannot be reached', () => {
    session.signIn(tokenResponse('t'));
    facade.signOut().subscribe();

    backend.expectOne('/api/v1/auth/logout').error(new ProgressEvent('error'));

    expect(session.isSignedIn()).toBe(false);
  });

  it('keeps no token in web storage', () => {
    facade.signIn('trader@demo.ledgerline.dev', 'secret').subscribe();
    backend.expectOne('/api/v1/auth/login').flush(tokenResponse('fresh'));

    const stored = [...Object.values({ ...window.localStorage }), ...Object.values({ ...window.sessionStorage })];
    expect(stored.join()).not.toContain('fresh');
  });
});

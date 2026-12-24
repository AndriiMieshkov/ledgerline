import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { authInterceptor, CSRF_HEADER } from './auth.interceptor';
import { SessionStore } from './session.store';
import { tokenResponse, unauthorized } from './testing';

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let session: InstanceType<typeof SessionStore>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    session = TestBed.inject(SessionStore);
    session.signIn(tokenResponse('old-token'));
  });

  afterEach(() => backend.verify());

  it('attaches the access token to API calls', () => {
    http.get('/api/v1/portfolios').subscribe();

    expect(backend.expectOne('/api/v1/portfolios').request.headers.get('Authorization')).toBe('Bearer old-token');
  });

  it('sends the CSRF header and no bearer token to auth endpoints', () => {
    http.post('/api/v1/auth/refresh', null).subscribe();

    const request = backend.expectOne('/api/v1/auth/refresh').request;
    expect(request.headers.get(CSRF_HEADER)).toBe('1');
    expect(request.headers.has('Authorization')).toBe(false);
    expect(request.withCredentials).toBe(true);
  });

  it('runs exactly one refresh for two parallel 401s and retries both once', () => {
    const results: unknown[] = [];
    http.get('/api/v1/portfolios').subscribe((r) => results.push(r));
    http.get('/api/v1/orders/1').subscribe((r) => results.push(r));

    backend.expectOne('/api/v1/portfolios').flush(null, unauthorized);
    backend.expectOne('/api/v1/orders/1').flush(null, unauthorized);

    const refreshes = backend.match('/api/v1/auth/refresh');
    expect(refreshes).toHaveLength(1);
    refreshes[0].flush(tokenResponse('new-token'));

    const retries = [backend.expectOne('/api/v1/portfolios'), backend.expectOne('/api/v1/orders/1')];
    for (const retry of retries) {
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new-token');
      retry.flush({ ok: true });
    }

    expect(results).toHaveLength(2);
    expect(session.accessToken()).toBe('new-token');
  });

  it('does not refresh again when the retried request is still 401', () => {
    let failed = false;
    http.get('/api/v1/portfolios').subscribe({ error: () => (failed = true) });

    backend.expectOne('/api/v1/portfolios').flush(null, unauthorized);
    backend.expectOne('/api/v1/auth/refresh').flush(tokenResponse('new-token'));
    backend.expectOne('/api/v1/portfolios').flush(null, unauthorized);

    backend.expectNone('/api/v1/auth/refresh');
    expect(failed).toBe(true);
  });

  it('ends the session and sends the user to sign in when the refresh fails', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    let failed = false;
    http.get('/api/v1/portfolios').subscribe({ error: () => (failed = true) });

    backend.expectOne('/api/v1/portfolios').flush(null, unauthorized);
    backend.expectOne('/api/v1/auth/refresh').flush(null, unauthorized);

    expect(failed).toBe(true);
    expect(session.isSignedIn()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login'], expect.objectContaining({ queryParams: expect.any(Object) }));
  });

  it('keeps the session when the refresh fails because the server is unavailable', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    let status: number | undefined;
    http.get('/api/v1/portfolios').subscribe({ error: (e: { status: number }) => (status = e.status) });

    backend.expectOne('/api/v1/portfolios').flush(null, unauthorized);
    backend.expectOne('/api/v1/auth/refresh').flush(null, { status: 503, statusText: 'Service Unavailable' });

    expect(status).toBe(503);
    expect(session.isSignedIn()).toBe(true);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('stays signed out when a refresh answers after the user signed out', () => {
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    http.get('/api/v1/portfolios').subscribe({ error: () => undefined });
    backend.expectOne('/api/v1/portfolios').flush(null, unauthorized);

    session.clear();
    backend.expectOne('/api/v1/auth/refresh').flush(tokenResponse('late-token'));

    expect(session.isSignedIn()).toBe(false);
  });

  it('leaves non-API requests alone', () => {
    http.get('/assets/config.json').subscribe();

    expect(backend.expectOne('/assets/config.json').request.headers.has('Authorization')).toBe(false);
  });
});

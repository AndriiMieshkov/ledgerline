import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiError } from './api-error';
import { problemInterceptor } from './problem.interceptor';

describe('problemInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([problemInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  const fail = (status: number, body: string | object): ApiError => {
    let error: unknown;
    http.get('/api/v1/x').subscribe({ error: (e: unknown) => (error = e) });
    backend.expectOne('/api/v1/x').flush(body, { status, statusText: 'x' });
    return error as ApiError;
  };

  it('maps problem details to a typed error with code, title, fields and correlation id', () => {
    const error = fail(400, {
      title: 'One or more fields are invalid.',
      code: 'validation_failed',
      correlationId: 'abc-123',
      errors: { limitPrice: ['Required.'] },
    });

    expect(error).toBeInstanceOf(ApiError);
    expect(error.code).toBe('validation_failed');
    expect(error.fieldErrors).toEqual({ limitPrice: ['Required.'] });
    expect(error.correlationId).toBe('abc-123');
  });

  it('falls back to the status when the body is not problem details', () => {
    const error = fail(502, 'Bad gateway');

    expect(error.code).toBe('http.502');
    expect(error.title).toBe('The request failed.');
  });

  it('reports a network failure as its own code', () => {
    let error: unknown;
    http.get('/api/v1/x').subscribe({ error: (e: unknown) => (error = e) });
    backend.expectOne('/api/v1/x').error(new ProgressEvent('error'));

    expect((error as ApiError).code).toBe('network.unavailable');
  });
});

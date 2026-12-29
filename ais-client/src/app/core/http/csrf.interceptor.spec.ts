import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { csrfInterceptor } from './csrf.interceptor';
import { environment } from '../../../environments/environment';

const api = (path: string) => `${environment.apiBaseUrl}${path}`;

describe('csrfInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(withInterceptors([csrfInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    document.cookie = 'XSRF-TOKEN=tok%2Ben; path=/';
  });

  afterEach(() => {
    backend.verify();
    document.cookie = 'XSRF-TOKEN=; path=/; expires=Thu, 01 Jan 1970 00:00:00 GMT';
  });

  for (const method of ['POST', 'PUT', 'PATCH', 'DELETE']) {
    it(`adds the decoded token and credentials to an API ${method}`, () => {
      http.request(method, api('api/x'), { body: {} }).subscribe();
      const req = backend.expectOne(api('api/x'));
      expect(req.request.headers.get('X-XSRF-TOKEN')).toBe('tok+en');
      expect(req.request.withCredentials).toBe(true);
      req.flush({});
    });
  }

  it('sends credentials but no token on an API GET', () => {
    http.get(api('api/x')).subscribe();
    const req = backend.expectOne(api('api/x'));
    expect(req.request.headers.has('X-XSRF-TOKEN')).toBe(false);
    expect(req.request.withCredentials).toBe(true);
    req.flush({});
  });

  it('sends no header when there is no token cookie', () => {
    document.cookie = 'XSRF-TOKEN=; path=/; expires=Thu, 01 Jan 1970 00:00:00 GMT';
    http.post(api('api/x'), {}).subscribe();
    const req = backend.expectOne(api('api/x'));
    expect(req.request.headers.has('X-XSRF-TOKEN')).toBe(false);
    req.flush({});
  });

  it('leaves requests to other origins untouched', () => {
    http.post('https://evil.example/collect', {}).subscribe();
    const req = backend.expectOne('https://evil.example/collect');
    expect(req.request.headers.has('X-XSRF-TOKEN')).toBe(false);
    expect(req.request.withCredentials).toBe(false);
    req.flush({});
  });

  it('does not treat a look-alike host as the API', () => {
    const api = new URL(environment.apiBaseUrl);
    const lookAlike = `${api.protocol}//${api.hostname}.evil.example/api/x`;
    http.post(lookAlike, {}).subscribe();
    const req = backend.expectOne(lookAlike);
    expect(req.request.headers.has('X-XSRF-TOKEN')).toBe(false);
    expect(req.request.withCredentials).toBe(false);
    req.flush({});
  });
});

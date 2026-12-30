import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideZonelessChangeDetection } from '@angular/core';
import { AuthService, SESSION_CHECK_TIMEOUT_MS } from './auth.service';
import { authInterceptor } from '../http/auth.interceptor';
import { httpErrorResponseInterceptor } from '../http/http-error-response.interceptor';
import { slowRequestInterceptor } from '../http/slow-request.interceptor';
import { Endpoints } from '../http/endpoints-config';
import { environment } from '../../../environments/environment';
import { ServerStatusService, SLOW_REQUEST_MS } from '../server-status/server-status.service';
import { ToastService } from '../../shared/toast/toast-service';

const api = (path: string) => `${environment.apiBaseUrl}${path}`;
const user = { id: 'u1', username: 'demo', roles: [] };
const failure = (status: number) => ({ status, statusText: 'Error' });

describe('AuthService session check', () => {
  let auth: AuthService;
  let backend: HttpTestingController;
  let toast: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideHttpClient(withInterceptors([slowRequestInterceptor, httpErrorResponseInterceptor, authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    auth = TestBed.inject(AuthService);
    backend = TestBed.inject(HttpTestingController);
    toast = vi.spyOn(TestBed.inject(ToastService), 'show');
  });

  afterEach(() => {
    backend.verify();
    vi.useRealTimers();
  });

  const me = () => backend.expectOne(api(Endpoints.checkAuth));
  const refresh = () => backend.expectOne(api(Endpoints.refresh));

  it.each([500, 503])('tries again after a %i and does not sign the user out', async status => {
    auth.checkAuth().subscribe();
    me().flush(null, failure(status));

    expect(auth.session()).toBe('checking');
    await vi.advanceTimersByTimeAsync(2000);
    me().flush(user);

    expect(auth.session()).toBe('signedIn');
    expect(toast).not.toHaveBeenCalled();
  });

  it('tries again when there is no connection', async () => {
    auth.checkAuth().subscribe();
    me().error(new ProgressEvent('error'));
    await vi.advanceTimersByTimeAsync(2000);
    me().flush(user);
    expect(auth.isLoggedIn()).toBe(true);
  });

  it('becomes unavailable, not signed out, when the server never answers', async () => {
    auth.checkAuth().subscribe();
    me();
    await vi.advanceTimersByTimeAsync(SESSION_CHECK_TIMEOUT_MS);

    expect(auth.session()).toBe('unavailable');
  });

  it('is signed out only after a 401 on both requests', () => {
    auth.checkAuth().subscribe();
    me().flush(null, failure(401));
    expect(auth.session()).toBe('checking');
    refresh().flush(null, failure(401));
    expect(auth.session()).toBe('signedOut');
  });

  it('repeats the refresh after a 503', async () => {
    auth.checkAuth().subscribe();
    me().flush(null, failure(401));
    refresh().flush(null, failure(503));
    await vi.advanceTimersByTimeAsync(2000);
    me().flush(null, failure(401));
    refresh().flush(null, { status: 204, statusText: 'No Content' });
    me().flush(user);
    expect(auth.session()).toBe('signedIn');
  });

  it('does not repeat a refresh that may already have used the token', async () => {
    auth.checkAuth().subscribe();
    me().flush(null, failure(401));
    refresh().flush(null, failure(500));
    expect(auth.session()).toBe('unavailable');
    await vi.advanceTimersByTimeAsync(20_000);
    backend.expectNone(api(Endpoints.checkAuth));
  });

  it('keeps a signed-in user signed in when the refresh gets no answer', () => {
    auth.checkAuth().subscribe();
    me().flush(user);
    let status = 0;
    TestBed.inject(HttpClient).get(api('api/a')).subscribe({ error: e => (status = e.status) });
    backend.expectOne(api('api/a')).flush(null, failure(401));
    refresh().flush(null, failure(503));

    expect(status).toBe(503);
    expect(auth.session()).toBe('signedIn');
  });

  it('ignores the late answer of an old check after a login', () => {
    auth.checkAuth().subscribe();
    me().flush(null, failure(401));
    const oldRefresh = refresh();
    auth.login({ username: 'demo', password: 'p', remember: false, code: '' }).subscribe();
    backend.expectOne(api(Endpoints.login)).flush(null, { status: 204, statusText: 'No Content' });
    me().flush(user);

    oldRefresh.flush(null, failure(401));

    expect(auth.session()).toBe('signedIn');
    expect(auth.userId()).toBe('u1');
  });

  it('lets a guard share the running check', async () => {
    auth.checkAuth().subscribe();
    const guard = auth.ensureSession();
    expect(auth.isPageWaiting()).toBe(true);
    me().flush(user); // expectOne: only one request
    expect(await guard).toBe(true);
    expect(auth.isPageWaiting()).toBe(false);
  });

  it('keeps a guard waiting while unavailable until the retry succeeds', async () => {
    const answered = vi.fn();
    auth.checkAuth().subscribe();
    void auth.ensureSession().then(answered);
    me();
    await vi.advanceTimersByTimeAsync(SESSION_CHECK_TIMEOUT_MS);
    expect(answered).not.toHaveBeenCalled();

    auth.checkAuth().subscribe();
    me().flush(user);
    await vi.advanceTimersByTimeAsync(0);
    expect(answered).toHaveBeenCalledWith(true);
  });

  it('reports a slow server after a few seconds, for uploads never', async () => {
    const status = TestBed.inject(ServerStatusService);
    const http = TestBed.inject(HttpClient);
    http.post(api('api/upload'), new FormData()).subscribe();
    await vi.advanceTimersByTimeAsync(SLOW_REQUEST_MS);
    expect(status.isSlow()).toBe(false);

    http.get(api('api/a')).subscribe();
    await vi.advanceTimersByTimeAsync(SLOW_REQUEST_MS);
    expect(status.isSlow()).toBe(true);
    backend.expectOne(api('api/a')).flush('ok');
    expect(status.isSlow()).toBe(false);
    backend.expectOne(api('api/upload')).flush('ok');
  });
});

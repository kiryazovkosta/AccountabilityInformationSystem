import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideZonelessChangeDetection } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService, UserResponse } from './auth.service';
import { environment } from '../../../environments/environment';
import { Endpoints } from '../http/endpoints-config';

const api = (path: string) => `${environment.apiBaseUrl}${path}`;
const user: UserResponse = {
  id: 'u1', username: 'kosta', email: 'k@example.com', fullName: 'K', image: null,
  createdAt: '', modifiedAt: '', roles: ['Admin'],
};

describe('AuthService', () => {
  let auth: AuthService;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('loads the user after a successful login', async () => {
    const result = firstValueFrom(auth.login({ username: 'kosta', password: 'p', remember: false, code: '' }));
    backend.expectOne(api(Endpoints.login)).flush(null, { status: 204, statusText: 'No Content' });
    backend.expectOne(api(Endpoints.checkAuth)).flush(user);

    expect(await result).toEqual({ success: true });
    expect(auth.isLoggedIn()).toBe(true);
    expect(auth.userId()).toBe('u1');
    expect(auth.isAdministrator()).toBe(true);
  });

  it('returns the setup token when the server asks for 2FA setup', async () => {
    const result = firstValueFrom(auth.login({ username: 'kosta', password: 'p', remember: false, code: '' }));
    backend.expectOne(api(Endpoints.login))
      .flush({ requiresTwoFactorSetup: true, setupToken: 'st' }, { status: 202, statusText: 'Accepted' });

    expect(await result).toEqual({ requiresTwoFactorSetup: true, setupToken: 'st' });
    expect(auth.isLoggedIn()).toBe(false);
    backend.expectNone(api(Endpoints.checkAuth));
  });

  it('fails the login on a 401 and stays signed out', async () => {
    const result = firstValueFrom(auth.login({ username: 'kosta', password: 'bad', remember: false, code: '' }));
    backend.expectOne(api(Endpoints.login)).flush({ detail: 'nope' }, { status: 401, statusText: 'Unauthorized' });

    await expect(result).rejects.toBeTruthy();
    expect(auth.isLoggedIn()).toBe(false);
  });

  it('treats a failed users/me as signed out', async () => {
    const result = firstValueFrom(auth.checkAuth());
    backend.expectOne(api(Endpoints.checkAuth)).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(await result).toBe(false);
    expect(auth.currentUser()).toBeNull();
  });

  it('is not an administrator without the Admin role', async () => {
    const result = firstValueFrom(auth.checkAuth());
    backend.expectOne(api(Endpoints.checkAuth)).flush({ ...user, roles: ['Member'] });
    await result;
    expect(auth.isAdministrator()).toBe(false);
  });

  it('clears the session on logout even when the server call fails', async () => {
    const signIn = firstValueFrom(auth.checkAuth());
    backend.expectOne(api(Endpoints.checkAuth)).flush(user);
    await signIn;

    const result = firstValueFrom(auth.logout());
    backend.expectOne(api(Endpoints.logout)).flush(null, { status: 500, statusText: 'Error' });

    expect(await result).toBe(false);
    expect(auth.isLoggedIn()).toBe(false);
    expect(auth.userId()).toBeNull();
  });

  it('sends change password with the 2FA code', () => {
    auth.changePassword({ oldPassword: 'a', newPassword: 'b', confirmPassword: 'b', code: '123456' }).subscribe();
    const req = backend.expectOne(api(Endpoints.changePassword));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ oldPassword: 'a', newPassword: 'b', confirmPassword: 'b', code: '123456' });
    req.flush(null, { status: 204, statusText: 'No Content' });
  });
});

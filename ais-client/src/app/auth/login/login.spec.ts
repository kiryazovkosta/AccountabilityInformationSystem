import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { EMAIL_NOT_CONFIRMED, Login } from './login';
import { AuthService } from '../../core/auth/auth.service';
import { HttpErrorService } from '../../core/http/http-error.service';
import { ToastService } from '../../shared/toast/toast-service';
import { Screen } from '../../testing/screen';

function render() {
  TestBed.configureTestingModule({
    imports: [Login],
    providers: [
      provideZonelessChangeDetection(),
      provideRouter([]),
      { provide: AuthService, useValue: { login: () => of({ success: true }) } },
      { provide: ToastService, useValue: { show: () => undefined } },
    ],
  });
  const fixture = TestBed.createComponent(Login);
  const errors = TestBed.inject(HttpErrorService);
  return { fixture, errors };
}

describe('Login', () => {
  it('offers a new confirmation email when the server says the email is not confirmed', async () => {
    const { fixture, errors } = render();
    errors.handle(new HttpErrorResponse({
      status: 403,
      error: { status: 403, detail: 'Please confirm your email address before signing in.', errors: { [EMAIL_NOT_CONFIRMED]: ['x'] } },
    }), { toast: false });
    await fixture.whenStable();
    const link = (fixture.nativeElement as HTMLElement).querySelector('.error-summary a[href="/auth/resend-email-confirmation"]');
    expect(link?.textContent).toContain('Send a new confirmation email');
  });

  it('does not offer it for a wrong password', async () => {
    const { fixture, errors } = render();
    errors.handle(new HttpErrorResponse({
      status: 401,
      error: { status: 401, detail: 'Invalid username or password!', errors: { 'ErrorCodes.Unauthorized': ['x'] } },
    }), { toast: false });
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).querySelector('.error-summary a[href="/auth/resend-email-confirmation"]')).toBeNull();
  });
});

describe('Login form', () => {
  const PATH = 'api/identity/auth/login';
  const me = { id: 'u1', username: 'maria', email: 'maria@example.com', fullName: 'Maria Petrova', roles: ['Member'] };

  async function submit(inputs: Record<string, unknown> = {}, remember = false): Promise<Screen<Login>> {
    const screen = new Screen(Login, { inputs });
    await screen.type('Username', 'maria');
    await screen.type('Password', 'K0st@123!');
    if (remember) {
      screen.element.querySelector<HTMLInputElement>('.remember-label input')!.click();
      await screen.settle();
    }
    await screen.click('Log In');
    return screen;
  }

  it.each([true, false])('sends "Remember me" as %s (AIS-075)', async remember => {
    const screen = await submit({}, remember);
    expect(screen.request('POST', PATH).request.body).toEqual(
      expect.objectContaining({ username: 'maria', password: 'K0st@123!', remember }));
  });

  it('opens the page the user wanted', async () => {
    const screen = await submit({ returnUrl: '/family/warranties' });
    await screen.answer(screen.request('POST', PATH), {});
    await screen.answer(screen.request('GET', 'api/identity/users/me'), me);
    expect(JSON.stringify(screen.navigations[0].target)).toContain('/family/warranties');
  });

  it('never follows a return address to another site', async () => {
    const screen = await submit({ returnUrl: '//evil.example' });
    await screen.answer(screen.request('POST', PATH), {});
    await screen.answer(screen.request('GET', 'api/identity/users/me'), me);
    expect(JSON.stringify(screen.navigations)).not.toContain('evil.example');
  });

  it('continues with the setup of two-factor authentication', async () => {
    const screen = await submit();
    await screen.answer(screen.request('POST', PATH), { requiresTwoFactorSetup: true, setupToken: 't' }, 202);
    expect(screen.navigations[0].target).toEqual(['/auth/setup-2fa']);
  });

  it('shows the answer of the server for a wrong password', async () => {
    const screen = await submit();
    await screen.refuse(screen.request('POST', PATH), 401, 'Invalid username, password or authenticator code!');
    expect(screen.text).toContain('Invalid username, password or authenticator code!');
    expect(screen.navigations).toEqual([]);
  });
});

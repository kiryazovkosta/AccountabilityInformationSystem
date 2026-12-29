import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { EMAIL_NOT_CONFIRMED, Login } from './login';
import { AuthService } from '../../core/auth/auth.service';
import { HttpErrorService } from '../../core/http/http-error.service';
import { ToastService } from '../../shared/toast/toast-service';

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

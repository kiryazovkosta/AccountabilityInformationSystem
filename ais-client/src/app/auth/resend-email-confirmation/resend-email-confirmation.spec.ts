import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ResendEmailConfirmation } from './resend-email-confirmation';
import { AuthService } from '../../core/auth/auth.service';
import { ToastService } from '../../shared/toast/toast-service';

function render(resendEmail: (r: { email: string }) => unknown) {
  TestBed.configureTestingModule({
    imports: [ResendEmailConfirmation],
    providers: [
      provideZonelessChangeDetection(),
      provideRouter([]),
      { provide: AuthService, useValue: { resendEmail } },
      { provide: ToastService, useValue: { show: () => undefined } },
    ],
  });
  return TestBed.createComponent(ResendEmailConfirmation);
}

async function submit(fixture: ReturnType<typeof render>, email: string) {
  await fixture.whenStable();
  const host = fixture.nativeElement as HTMLElement;
  const input = host.querySelector('input[type="email"]') as HTMLInputElement;
  input.value = email;
  input.dispatchEvent(new Event('input'));
  await fixture.whenStable();
  host.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
}

describe('ResendEmailConfirmation', () => {
  it('posts the email and shows a message that does not reveal whether the account exists', async () => {
    const calls: { email: string }[] = [];
    const fixture = render((r) => { calls.push(r); return of(undefined); });

    await submit(fixture, 'someone@example.com');

    expect(calls).toEqual([{ email: 'someone@example.com' }]);
    const banner = (fixture.nativeElement as HTMLElement).querySelector('[role="status"]');
    expect(banner?.textContent).toContain('If an account with this email is waiting for confirmation');
  });

  it('shows no success message when the request fails', async () => {
    const fixture = render(() => throwError(() => new Error('429')));

    await submit(fixture, 'someone@example.com');

    expect((fixture.nativeElement as HTMLElement).querySelector('[role="status"]')).toBeNull();
  });
});

import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { provideRouter, Router } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { ConfirmEmail } from './confirm-email';
import { AuthService, ConfirmEmailResponse } from '../../core/auth/auth.service';

async function render(response: Observable<ConfirmEmailResponse>) {
  const confirmEmail = vi.fn(() => response);
  TestBed.configureTestingModule({
    imports: [ConfirmEmail],
    providers: [
      provideZonelessChangeDetection(),
      provideRouter([]),
      { provide: AuthService, useValue: { confirmEmail } },
    ],
  });
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
  const fixture = TestBed.createComponent(ConfirmEmail);
  fixture.componentRef.setInput('userId', 'u1');
  fixture.componentRef.setInput('code', 'abc');
  await fixture.whenStable();
  return { element: fixture.nativeElement as HTMLElement, confirmEmail, navigate };
}

describe('ConfirmEmail', () => {
  it('confirms with the values from the link and offers login', async () => {
    const { element, confirmEmail } = await render(of({ requiresTwoFactorSetup: false }));
    expect(confirmEmail).toHaveBeenCalledWith('u1', 'abc');
    expect(element.textContent).toContain('You can now log in.');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/auth/login');
  });

  it('sends users who want 2FA to login first, not straight to setup', async () => {
    const { element, navigate } = await render(of({ requiresTwoFactorSetup: true }));
    expect(element.textContent).toContain('Log in to set up two-factor authentication.');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/auth/login');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('explains a failed confirmation', async () => {
    const { element } = await render(throwError(() => new Error('expired')));
    expect(element.textContent).toContain('Verification failed.');
    expect(element.querySelector('a')).toBeNull();
  });
});

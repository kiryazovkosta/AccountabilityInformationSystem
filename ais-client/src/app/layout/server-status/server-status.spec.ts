import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AuthService, SessionState } from '../../core/auth/auth.service';
import { ServerStatusService } from '../../core/server-status/server-status.service';
import { ServerStatus } from './server-status';

async function render(session: SessionState, slow: boolean) {
  const checkAuth = vi.fn(() => of(true));
  TestBed.configureTestingModule({
    providers: [
      provideZonelessChangeDetection(),
      { provide: AuthService, useValue: { session: signal(session), checkAuth } },
      { provide: ServerStatusService, useValue: { isSlow: signal(slow) } },
    ],
  });
  const fixture = TestBed.createComponent(ServerStatus);
  await fixture.whenStable();
  return { element: fixture.nativeElement as HTMLElement, checkAuth };
}

describe('ServerStatus', () => {
  it('shows nothing while the server answers quickly', async () => {
    expect((await render('checking', false)).element.textContent?.trim()).toBe('');
  });

  it('explains a slow start', async () => {
    expect((await render('checking', true)).element.textContent).toContain('The server is starting');
  });

  it('offers to try again when the server is unavailable', async () => {
    const { element, checkAuth } = await render('unavailable', false);
    element.querySelector('button')!.click();
    expect(checkAuth).toHaveBeenCalledOnce();
  });
});

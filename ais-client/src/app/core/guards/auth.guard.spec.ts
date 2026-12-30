import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot, UrlTree } from '@angular/router';
import { authGuard } from './auth.guard';
import { AuthService } from '../auth/auth.service';

function run(loggedIn: boolean) {
  TestBed.configureTestingModule({
    providers: [
      provideZonelessChangeDetection(),
      provideRouter([]),
      { provide: AuthService, useValue: { ensureSession: async () => loggedIn } },
    ],
  });
  return TestBed.runInInjectionContext(() =>
    authGuard({} as ActivatedRouteSnapshot, { url: '/family/warranties?page=2' } as RouterStateSnapshot)
  );
}

describe('authGuard', () => {
  it('lets a signed-in user in', async () => {
    expect(await run(true)).toBe(true);
  });

  it('sends anonymous visitors to login with the page they wanted', async () => {
    const tree = (await run(false)) as UrlTree;
    expect(tree.toString()).toBe('/auth/login?returnUrl=%2Ffamily%2Fwarranties%3Fpage%3D2');
  });
});

import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot, UrlTree } from '@angular/router';
import { of } from 'rxjs';
import { authGuard } from './auth.guard';
import { AuthService } from '../auth/auth.service';

function run(state: { loggedIn: boolean; serverSaysLoggedIn: boolean }) {
  const checkAuth = vi.fn(() => of(state.serverSaysLoggedIn));
  TestBed.configureTestingModule({
    providers: [
      provideZonelessChangeDetection(),
      provideRouter([]),
      { provide: AuthService, useValue: { isLoggedIn: signal(state.loggedIn), checkAuth } },
    ],
  });
  const result = TestBed.runInInjectionContext(() =>
    authGuard({} as ActivatedRouteSnapshot, { url: '/family/warranties?page=2' } as RouterStateSnapshot)
  );
  return { result, checkAuth };
}

describe('authGuard', () => {
  it('lets a signed-in user in without asking the server', async () => {
    const { result, checkAuth } = run({ loggedIn: true, serverSaysLoggedIn: false });
    expect(await result).toBe(true);
    expect(checkAuth).not.toHaveBeenCalled();
  });

  it('restores the session from the server after a reload', async () => {
    const { result, checkAuth } = run({ loggedIn: false, serverSaysLoggedIn: true });
    expect(await result).toBe(true);
    expect(checkAuth).toHaveBeenCalledOnce();
  });

  it('sends anonymous visitors to login with the page they wanted', async () => {
    const { result } = run({ loggedIn: false, serverSaysLoggedIn: false });
    const tree = (await result) as UrlTree;
    expect(tree.toString()).toBe('/auth/login?returnUrl=%2Ffamily%2Fwarranties%3Fpage%3D2');
  });
});

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { Header } from './header';
import { AuthService, SessionState } from '../../core/auth/auth.service';

function render(session: SessionState, admin = false) {
  let signedOut = 0;
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      {
        provide: AuthService,
        useValue: {
          session: signal(session),
          isLoggedIn: signal(session === 'signedIn'),
          isAdministrator: signal(admin),
          currentUser: signal(session === 'signedIn' ? { fullName: 'Maria Petrova' } : null),
          logout: () => { signedOut++; return of(true); },
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(Header);
  fixture.detectChanges();
  const element = fixture.nativeElement as HTMLElement;
  return { fixture, element, links: () => Array.from(element.querySelectorAll('a')).map(a => a.textContent?.trim()), signedOut: () => signedOut };
}

describe('Header', () => {
  it('offers only Home and Login to visitors', () => {
    expect(render('signedOut').links()).toEqual(['Home', 'Login']);
  });

  it('does not offer Login while it is not clear who is signed in', () => {
    expect(render('checking').links()).toEqual(['Home']);
  });

  it('shows the Administration menu only to administrators', () => {
    expect(render('signedIn').links()).not.toContain('Administration');
    TestBed.resetTestingModule();
    expect(render('signedIn', true).links()).toContain('Administration');
  });

  it('opens one submenu at a time and closes it with a click elsewhere', () => {
    const { fixture, element } = render('signedIn', true);
    const open = () => element.querySelectorAll('.show-submenu').length;
    const menu = (name: string) => Array.from(element.querySelectorAll('a')).find(a => a.textContent?.trim() === name)!;
    menu('Family').click();
    menu('Administration').click();
    fixture.detectChanges();
    expect(open()).toBe(1);
    document.body.click();
    fixture.detectChanges();
    expect(open()).toBe(0);
  });

  it('signs out and goes home', () => {
    const { element, signedOut } = render('signedIn');
    const targets: unknown[] = [];
    TestBed.inject(Router).navigate = async target => !!targets.push(target);
    element.querySelector<HTMLButtonElement>('.logout-btn')!.click();
    expect(signedOut()).toBe(1);
    expect(targets).toEqual([['/home']]);
  });
});

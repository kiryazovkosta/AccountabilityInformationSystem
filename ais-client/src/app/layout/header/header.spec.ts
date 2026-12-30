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
          currentUser: signal(session === 'signedIn' ? { fullName: 'Maria Petrova', email: 'maria@example.com' } : null),
          logout: () => { signedOut++; return of(true); },
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(Header);
  fixture.detectChanges();
  const element = fixture.nativeElement as HTMLElement;
  return { fixture, element, links: () => Array.from(element.querySelectorAll('nav a, nav .submenu-toggle')).map(a => a.textContent?.trim()), signedOut: () => signedOut };
}

describe('Header', () => {
  it('offers only Home, Register and Login to visitors', () => {
    expect(render('signedOut').links()).toEqual(['Home', 'Register', 'Login']);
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
    const menu = (name: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('.submenu-toggle')).find(b => b.textContent?.trim() === name)!;
    menu('Family').click();
    menu('Administration').click();
    fixture.detectChanges();
    expect(open()).toBe(1);
    expect(menu('Family').getAttribute('aria-expanded')).toBe('false');
    expect(menu('Administration').getAttribute('aria-expanded')).toBe('true');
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

  it('opens the mobile menu with the button and says so to screen readers', () => {
    const { fixture, element } = render('signedOut');
    const button = element.querySelector<HTMLButtonElement>('.hamburger')!;
    expect(button.getAttribute('aria-controls')).toBe('main-menu');
    expect(button.getAttribute('aria-expanded')).toBe('false');
    button.click();
    fixture.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(element.querySelector('.nav-menu')!.classList).toContain('active');
    expect(document.documentElement.classList).toContain('menu-open');
    button.click();
    fixture.detectChanges();
    expect(element.querySelector('.nav-menu')!.classList).not.toContain('active');
    expect(document.documentElement.classList).not.toContain('menu-open');
  });

  it('closes the mobile menu with the backdrop and with Escape, and gives focus back to the button', () => {
    const { fixture, element } = render('signedIn');
    const button = element.querySelector<HTMLButtonElement>('.hamburger')!;
    const isOpen = () => element.querySelector('.nav-menu')!.classList.contains('active');
    const focus = vi.spyOn(button, 'focus');

    button.click();
    fixture.detectChanges();
    element.querySelector<HTMLElement>('.menu-backdrop')!.click();
    fixture.detectChanges();
    expect(isOpen()).toBe(false);
    expect(focus).toHaveBeenCalledTimes(1);

    button.click();
    fixture.detectChanges();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(isOpen()).toBe(false);
    expect(focus).toHaveBeenCalledTimes(2);
  });

  it('closes the mobile menu on any navigation', async () => {
    const { fixture, element } = render('signedIn');
    element.querySelector<HTMLButtonElement>('.hamburger')!.click();
    fixture.detectChanges();
    await TestBed.inject(Router).navigateByUrl('/');
    fixture.detectChanges();
    expect(element.querySelector('.nav-menu')!.classList).not.toContain('active');
    expect(document.documentElement.classList).not.toContain('menu-open');
  });

  it('shows who is signed in at the top of the account menu', () => {
    const { element } = render('signedIn');
    expect(element.querySelector('.user-header')!.textContent).toContain('maria@example.com');
  });
});

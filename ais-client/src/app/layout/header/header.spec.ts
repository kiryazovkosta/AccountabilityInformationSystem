import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { Header } from './header';
import { AuthService } from '../../core/auth/auth.service';

describe('Header menu (AIS-059)', () => {
  it('has no administration item that does nothing', async () => {
    TestBed.configureTestingModule({
      imports: [Header],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        {
          provide: AuthService,
          useValue: { isLoggedIn: signal(true), isAdministrator: signal(true), userName: signal('admin'), currentUser: signal(null) },
        },
      ],
    });
    const fixture = TestBed.createComponent(Header);
    await fixture.whenStable();

    const items = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.submenu a'));
    expect(items.map(item => item.textContent?.trim())).toEqual(['Warranties', 'Brands', 'Users', 'Profile', 'Change Password']);
    expect(items.every(item => item.hasAttribute('href'))).toBe(true);
  });
});

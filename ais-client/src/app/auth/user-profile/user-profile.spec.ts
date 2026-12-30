import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { UserProfile } from './user-profile';
import { AuthService } from '../../core/auth/auth.service';

function render(user: object | null): HTMLElement {
  TestBed.configureTestingModule({ providers: [{ provide: AuthService, useValue: { currentUser: signal(user) } }] });
  const fixture = TestBed.createComponent(UserProfile);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

describe('UserProfile', () => {
  it('shows the signed-in user with initials instead of a photo', () => {
    const page = render({
      id: 'u1', username: 'maria', email: 'maria@example.com', fullName: 'Maria Petrova', image: null, createdAt: '2026-01-02T00:00:00Z', modifiedAt: '',
    });
    expect(page.querySelector('h1')?.textContent).toBe('Maria Petrova');
    expect(page.textContent).toContain('MP');
    expect(page.textContent).toContain('maria@example.com');
    expect(page.textContent).not.toContain('Last Updated');
  });

  it('shows nothing when nobody is signed in', () => {
    expect(render(null).textContent?.trim()).toBe('');
  });
});

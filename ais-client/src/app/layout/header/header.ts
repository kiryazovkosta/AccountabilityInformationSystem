import {
  ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, HostListener, inject, signal, viewChild
} from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationStart, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter } from 'rxjs';
import { APP_ROUTES } from '../../core/app-routes';
import { AuthService } from '../../core/auth/auth.service';

/** Matches the breakpoint in header.css: below it the menu is a drawer behind the hamburger button. */
const DRAWER_QUERY = '(max-width: 900px)';

@Component({
  selector: 'app-header',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './header.html',
  styleUrl: './header.css',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class Header {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly menuButton = viewChild.required<ElementRef<HTMLButtonElement>>('menuButton');

  readonly session = this.authService.session;
  readonly isLoggedIn = this.authService.isLoggedIn;
  readonly isAdministrator = this.authService.isAdministrator;
  readonly userName = computed(() => this.authService.currentUser()?.fullName ?? null);
  readonly userEmail = computed(() => this.authService.currentUser()?.email ?? null);
  readonly isMenuOpen = signal(false);
  readonly openSubmenuId = signal<string | null>(null);

  constructor() {
    // The page behind the open drawer must not scroll.
    effect(() => this.document.documentElement.classList.toggle('menu-open', this.isMenuOpen()));
    inject(DestroyRef).onDestroy(() => this.document.documentElement.classList.remove('menu-open'));

    // Any navigation closes the menu, including the back button and links outside the header.
    this.router.events
      .pipe(filter(event => event instanceof NavigationStart), takeUntilDestroyed())
      .subscribe(() => this.closeMenu());

    // Turning a tablet or widening the window past the breakpoint leaves no hidden drawer open.
    const drawer = this.document.defaultView?.matchMedia?.(DRAWER_QUERY);
    if (drawer) {
      const onChange = (query: MediaQueryListEvent) => { if (!query.matches) this.closeMenu(); };
      drawer.addEventListener('change', onChange);
      inject(DestroyRef).onDestroy(() => drawer.removeEventListener('change', onChange));
    }
  }

  toggleMenu(): void {
    if (this.isMenuOpen()) {
      this.closeMenu();
    } else {
      this.isMenuOpen.set(true);
    }
  }

  logout(): void {
    this.closeMenu();
    // AuthService.logout() never errors and clears the local session either way.
    this.authService.logout().subscribe(() => this.router.navigate([APP_ROUTES.HOME]));
  }

  /** Closes the menu; `returnFocus` puts the keyboard focus back on the menu button (Escape, backdrop). */
  closeMenu(returnFocus = false): void {
    const wasOpen = this.isMenuOpen();
    this.isMenuOpen.set(false);
    this.openSubmenuId.set(null);
    if (returnFocus && wasOpen) {
      this.menuButton().nativeElement.focus();
    }
  }

  toggleSubmenu(id: string, event: Event): void {
    event.preventDefault();
    this.openSubmenuId.update(current => (current === id ? null : id));
  }

  closeSubmenu(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.openSubmenuId.set(null);
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.isMenuOpen()) {
      this.closeMenu(true);
    } else {
      this.openSubmenuId.set(null);
    }
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!(event.target as HTMLElement).closest('.has-submenu')) {
      this.openSubmenuId.set(null);
    }
  }
}

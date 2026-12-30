import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { Header } from "./layout/header/header";
import { Footer } from "./layout/footer/footer";
import { Toaster } from "./shared/toast/toaster/toaster";
import { ServerStatus } from "./layout/server-status/server-status";
import { AuthService } from "./core/auth/auth.service";
import { ConfirmDialog } from "./shared/confirm-dialog/confirm-dialog/confirm-dialog";

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Header, ServerStatus, Footer, Toaster, ConfirmDialog],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  /** A protected page was opened and it is not clear yet whether the user is signed in. */
  protected readonly isCheckingSession = computed(() =>
    this.authService.isPageWaiting() && this.router.currentNavigation() !== null
  );
  protected readonly title = signal('ais-client');
}

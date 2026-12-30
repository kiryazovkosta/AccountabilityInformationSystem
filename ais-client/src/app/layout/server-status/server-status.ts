import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { ServerStatusService } from '../../core/server-status/server-status.service';

/** Tells the user why nothing happens yet: the server is starting, or cannot be reached. */
@Component({
  selector: 'app-server-status',
  templateUrl: './server-status.html',
  styleUrl: './server-status.css',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ServerStatus {
  private readonly authService = inject(AuthService);
  protected readonly session = this.authService.session;
  protected readonly isSlow = inject(ServerStatusService).isSlow;

  protected retry(): void {
    this.authService.checkAuth().subscribe();
  }
}

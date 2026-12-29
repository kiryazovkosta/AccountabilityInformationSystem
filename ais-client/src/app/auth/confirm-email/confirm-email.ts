import { rxResource } from '@angular/core/rxjs-interop';
import { AuthService } from '../../core/auth/auth.service';
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { APP_ROUTES } from '../../core/app-routes';

@Component({
  selector: 'app-confirm-email',
  imports: [RouterLink],
  templateUrl: './confirm-email.html',
  styleUrl: './confirm-email.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmEmail {
  private readonly authService: AuthService = inject(AuthService);
  protected readonly loginRoute = APP_ROUTES.LOGIN;

  userId = input.required<string>();
  code = input.required<string>();

  confirmResource = rxResource({
    params: () => ({ userId: this.userId(), code: this.code() }),
    stream: ({params}) => this.authService.confirmEmail(params.userId, params.code),
  });
}

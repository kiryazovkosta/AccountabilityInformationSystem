import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ResendEmailConfirmationRequest } from './resend-email-confirmation-request';
import { email, form, FormField, FormRoot, required, schema } from '@angular/forms/signals';
import { FormError } from "../../shared/form-error/form-error";
import { AuthService } from '../../core/auth/auth.service';
import { firstValueFrom } from 'rxjs';

const initialState: ResendEmailConfirmationRequest = {
  email: ''
}

export const resendSchema = schema<ResendEmailConfirmationRequest>((path) => {
  required(path.email, { message: 'Email is required.' });
  email(path.email, { message: 'Email is not valid.' });
});

@Component({
  selector: 'app-resend-email-confirmation',
  imports: [FormField, FormRoot, FormError],
  templateUrl: './resend-email-confirmation.html',
  styleUrl: './resend-email-confirmation.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResendEmailConfirmation {

  authService: AuthService = inject(AuthService);
  protected readonly resendRequest = signal<ResendEmailConfirmationRequest>(initialState);

  /** Set once the request went through. The text never says whether the account exists (AIS-019). */
  protected readonly sent = signal(false);

  protected readonly resendForm = form(
    this.resendRequest,
    resendSchema,
    {
      submission: {
        action: async () => {
          this.sent.set(false);
          try {
            await firstValueFrom(this.authService.resendEmail(this.resendForm().value()));
            this.sent.set(true);
          } catch {
            // The error interceptor shows the problem (for example 429 Too many requests).
          }
        }
      },
    });
}

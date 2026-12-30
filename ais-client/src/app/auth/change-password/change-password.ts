import { Component, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { form, FormField, schema, FormRoot, required, FieldTree, validate } from '@angular/forms/signals';
import { FormError } from "../../shared/form-error/form-error";
import { AuthService } from '../../core/auth/auth.service';
import { HttpErrorService } from '../../core/http/http-error.service';
import { ToastService } from '../../shared/toast/toast-service';
import { PASSWORD_HINT, passwordPolicy } from '../../shared/validation/password';

export interface ChangePasswordRequest {
  oldPassword: string,
  newPassword: string,
  confirmPassword: string,
  code: string,
}

const initialState: ChangePasswordRequest = {
  oldPassword: '',
  newPassword: '',
  confirmPassword: '',
  code: ''
}

export const changePasswordSchema = schema<ChangePasswordRequest>(
  (path) => {
    required(path.oldPassword, { message: 'Current password is required!'});
    passwordPolicy(path.newPassword, 'New password');
    required(path.confirmPassword, { message: 'Confirming of new password is required!'});
    validate(path.confirmPassword, ({value, valueOf}) => {
      const confirmPassword = value();
      const newPassword = valueOf(path.newPassword);
      if (confirmPassword !== newPassword) {
        return {
          kind: "passwordMismatch",
          message: "Passwords do not match",
        };
      }

      return null;
    })
  });

@Component({
  selector: 'app-change-password',
  imports: [FormError, FormField, FormRoot ],
  templateUrl: './change-password.html',
  styleUrl: './change-password.css',
})
export class ChangePassword {
  readonly #authService = inject(AuthService);
  readonly #toaster = inject(ToastService);
  protected readonly httpErrorService = inject(HttpErrorService);
  protected readonly passwordHint = PASSWORD_HINT;
  protected readonly changePasswordRequest = signal<ChangePasswordRequest>(initialState);
  protected readonly changePasswordForm = form(
    this.changePasswordRequest,
    changePasswordSchema,
    {
      submission: {
        action: async (form) => {
          this.httpErrorService.clear();
          try {
            await firstValueFrom(this.#authService.changePassword(this.changePasswordForm().value()));
            this.resetForm();
            this.#toaster.show('Your password was changed. Your other devices were signed out.', 'success');
          } catch {
            // interceptor handles error display
          }
        }
      }
    }
  );

  protected resetForm() {
    this.changePasswordRequest.set(initialState);
    this.changePasswordForm().reset();
  }

  protected ariaInvalidState(field: FieldTree<unknown>): boolean | undefined {
    return field().touched() && !field().pending()
      ? field().errors().length > 0
      : undefined;
  }
}

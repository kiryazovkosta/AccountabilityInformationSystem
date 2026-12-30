import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { finalize, Observable } from 'rxjs';
import { UsersService } from './users.service';
import { UserListResponse } from './user-list.response';
import { APP_ROUTES } from '../../../../core/app-routes';
import { AuthService } from '../../../../core/auth/auth.service';
import { ConfirmDialogService } from '../../../../shared/confirm-dialog/confirm-dialog-service';
import { ToastService } from '../../../../shared/toast/toast-service';

/** The roles the API knows (Role.cs). */
export const ALL_ROLES = ['Admin', 'FlowUser', 'Member'] as const;

@Component({
  selector: 'app-users-list',
  imports: [RouterLink],
  templateUrl: './users-list.html',
  styleUrl: './users-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [UsersService],
})
export class UsersList {
  readonly #confirmDialogService = inject(ConfirmDialogService);
  readonly #toaster = inject(ToastService);
  protected readonly usersService = inject(UsersService);
  protected readonly routes = APP_ROUTES;
  protected readonly allRoles = ALL_ROLES;
  /** The server refuses changes to the own account, so there are no buttons for it. */
  protected readonly ownId = inject(AuthService).userId;

  protected readonly busy = signal(false);
  protected readonly editing = signal<{ id: string; roles: string[] } | null>(null);

  protected async onLock(user: UserListResponse): Promise<void> {
    const confirmed = await this.#confirmDialogService.confirm({
      title: `Lock ${user.username}?`,
      message: 'The user is signed out everywhere and cannot sign in until an administrator unlocks the account.',
      confirmText: 'Lock',
      variant: 'danger',
    });
    if (confirmed) {
      this.#run(this.usersService.lock(user.id), `${user.username} is locked.`);
    }
  }

  protected onUnlock(user: UserListResponse): void {
    this.#run(this.usersService.unlock(user.id), `${user.username} can sign in again.`);
  }

  protected async onResetTwoFactor(user: UserListResponse): Promise<void> {
    const confirmed = await this.#confirmDialogService.confirm({
      title: `Reset two-factor authentication of ${user.username}?`,
      message: 'Until a new authenticator is set up, the password alone is enough to sign in. First make sure that the user really asked for this.',
      confirmText: 'Reset',
      variant: 'danger',
    });
    if (confirmed) {
      this.#run(this.usersService.resetTwoFactor(user.id), `Two-factor authentication of ${user.username} was reset.`);
    }
  }

  protected onEditRoles(user: UserListResponse): void {
    this.editing.set({ id: user.id, roles: [...user.roles] });
  }

  protected onToggleRole(role: string): void {
    this.editing.update(edit =>
      edit && {
        ...edit,
        roles: edit.roles.includes(role) ? edit.roles.filter(r => r !== role) : [...edit.roles, role],
      });
  }

  protected onSaveRoles(user: UserListResponse): void {
    const edit = this.editing();
    if (edit) {
      this.#run(this.usersService.changeRoles(user.id, edit.roles), `The roles of ${user.username} were changed.`);
    }
  }

  // The error interceptor shows a toast when the server refuses.
  #run(action: Observable<void>, message: string): void {
    this.busy.set(true);
    action.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => {
        this.editing.set(null);
        this.#toaster.show(message, 'success');
        this.usersService.users.reload();
      },
      error: () => undefined,
    });
  }
}

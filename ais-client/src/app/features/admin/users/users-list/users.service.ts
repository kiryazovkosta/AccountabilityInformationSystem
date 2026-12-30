import { inject, Injectable } from '@angular/core';
import { HttpClient, httpResource } from '@angular/common/http';
import { Observable } from 'rxjs';
import { apiUrl, Endpoints } from '../../../../core/http/endpoints-config';
import { AuthService } from '../../../../core/auth/auth.service';
import { UserListResponse } from './user-list.response';

@Injectable()
export class UsersService {
  private readonly authService = inject(AuthService);
  private readonly http = inject(HttpClient);

  readonly users = httpResource<UserListResponse[]>(() =>
    this.authService.isAdministrator()
      ? { url: apiUrl(Endpoints.adminUsers) }
      : undefined
  );

  // AIS-070: the server ends the sessions of the user, so every action counts at once.
  lock(id: string): Observable<void> {
    return this.http.post<void>(apiUrl(Endpoints.adminUsers, id, 'lock'), null);
  }

  unlock(id: string): Observable<void> {
    return this.http.post<void>(apiUrl(Endpoints.adminUsers, id, 'unlock'), null);
  }

  resetTwoFactor(id: string): Observable<void> {
    return this.http.post<void>(apiUrl(Endpoints.adminUsers, id, 'reset-two-factor'), null);
  }

  changeRoles(id: string, roles: string[]): Observable<void> {
    return this.http.put<void>(apiUrl(Endpoints.adminUsers, id, 'roles'), { roles });
  }
}

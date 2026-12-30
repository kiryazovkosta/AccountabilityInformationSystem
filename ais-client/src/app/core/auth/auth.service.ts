import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal, computed } from '@angular/core';
import { Router } from '@angular/router';
import { LoginUserRequest } from '../../auth/login/login-user.request';
import { BehaviorSubject, defer, firstValueFrom, Observable, of, throwError, timer, TimeoutError } from 'rxjs';
import { catchError, filter, finalize, map, retry, shareReplay, switchMap, tap, timeout } from 'rxjs/operators';
import { anonymousRequest, inlineErrors, silentRequest } from '../http/http-context';
import { canRetryAutomatically, isServerNotReady } from '../http/server-not-ready';
import { ServerStatusService } from '../server-status/server-status.service';
import { ToastService } from '../../shared/toast/toast-service';
import { APP_ROUTES } from '../app-routes';
import { RegisterUserRequest } from '../../auth/register-user/register-user.request';
import { environment } from '../../../environments/environment';
import { Endpoints } from '../http/endpoints-config';
import { ResendEmailConfirmationRequest } from '../../auth/resend-email-confirmation/resend-email-confirmation-request';
import { ResetPasswordRequest } from '../../auth/reset-password/reset-password.request';
import { ChangePasswordRequest } from '../../auth/change-password/change-password';
import { NewDeviceRequest } from '../../auth/new-device/new-device.request';

export interface UserResponse {
  id: string;
  username: string;
  email: string;
  fullName: string;
  image: string | null;
  createdAt: string;
  modifiedAt: string;
  roles?: string[];
}

export interface ConfirmEmailResponse {
  /** The user wants 2FA but has not set it up yet; setup starts after sign-in. */
  requiresTwoFactorSetup: boolean;
}

export interface Setup2faResponse {
  qrCodeBase64: string;
  manualEntryKey: string;
}

export interface Verify2faResponse {
  recoveryCodes: string[];
}

/** 'unavailable': the server gave no answer, so nobody knows whether the user is signed in. */
export type SessionState = 'checking' | 'signedIn' | 'signedOut' | 'unavailable';

/** A paused Azure SQL database generally resumes within about a minute. */
export const SESSION_CHECK_TIMEOUT_MS = 90_000;

export type LoginResult =
  | { success: true }
  | { requiresTwoFactorSetup: true; setupToken: string };

interface LoginTwoFactorSetupRequired {
    requiresTwoFactorSetup: true;
    setupToken: string;
}

@Injectable({providedIn: 'root'})
export class AuthService {
    private readonly httpClient = inject(HttpClient);
    private readonly router = inject(Router);
    private readonly toastService = inject(ToastService);
    private readonly serverStatus = inject(ServerStatusService);

    /** The refresh call currently in flight, shared by every request that hit a 401 at the same time. */
    private refreshInFlight$: Observable<boolean> | null = null;

    private _isLoggedIn = signal<boolean>(false);
    private _currentUser = signal<UserResponse | null>(null);

    private readonly _session = signal<SessionState>('checking');
    private readonly sessionChanges = new BehaviorSubject<SessionState>('checking');
    /** Changes with every new check, sign-in and sign-out, so a late answer to an older request is ignored. */
    private sessionVersion = 0;
    private readonly guardsWaiting = signal(0);

    public readonly session = this._session.asReadonly();
    /** A protected page is waiting for the session check. */
    public readonly isPageWaiting = computed(() => this.guardsWaiting() > 0);

    public isLoggedIn = this._isLoggedIn.asReadonly();
    public currentUser = this._currentUser.asReadonly();

    /** Id of the signed-in user, or null. Data resources key on it so they reset on logout. */
    public userId = computed(() => this._currentUser()?.id ?? null);

    public isAdministrator = computed(() =>
        this._currentUser()?.roles?.some(r => r.toLowerCase() === 'admin') ?? false
    );

    register(request: RegisterUserRequest): Observable<boolean> {
        return this.httpClient.post(`${environment.apiBaseUrl}${Endpoints.register}`,
            request, { observe: 'response', context: inlineErrors(anonymousRequest()) })
            .pipe(
                map(response => response.ok)
            );
    }

    confirmEmail(userId: string, code: string): Observable<ConfirmEmailResponse> {
        return this.httpClient.get<ConfirmEmailResponse>(
            `${environment.apiBaseUrl}${Endpoints.confirmEmail}`,
            { params: { userId, code }, context: anonymousRequest() }
        );
    }

    /** AIS-019: POST with a JSON body; the server always answers 204, whether or not the account exists. */
    resendEmail(request: ResendEmailConfirmationRequest): Observable<void> {
        return this.httpClient.post<void>(
            `${environment.apiBaseUrl}${Endpoints.resendConfirmationEmail}`,
            request,
            { context: anonymousRequest() }
        );
    }

    setup2fa(setupToken: string): Observable<Setup2faResponse> {
        return this.httpClient.post<Setup2faResponse>(
            `${environment.apiBaseUrl}${Endpoints.setup2fa}`,
            { setupToken },
            { context: anonymousRequest() }
        );
    }

    verify2fa(setupToken: string, code: string): Observable<Verify2faResponse> {
        return this.httpClient.post<Verify2faResponse>(
            `${environment.apiBaseUrl}${Endpoints.verify2fa}`,
            { setupToken, code },
            { context: inlineErrors(anonymousRequest()) }
        );
    }

    login(request: LoginUserRequest): Observable<LoginResult> {
        return this.httpClient.post<LoginTwoFactorSetupRequired>(
            `${environment.apiBaseUrl}${Endpoints.login}`,
            request,
            { observe: 'response', context: inlineErrors(anonymousRequest()) }
        ).pipe(
            switchMap(response => {
                if (response.status === 202 && response.body?.requiresTwoFactorSetup) {
                    return of({ requiresTwoFactorSetup: true, setupToken: response.body.setupToken } as LoginResult);
                }
                return this.checkAuth().pipe(map(() => ({ success: true } as LoginResult)));
            })
        );
    }

    logout(): Observable<boolean> {
        return this.httpClient.post<void>(`${environment.apiBaseUrl}${Endpoints.logout}`,
            {},
            { context: anonymousRequest() })
            .pipe(
                map(() => true),
                catchError(() => of(false)),
                // Clear the local session whether or not the server call succeeded.
                finalize(() => {
                    this.sessionVersion++;
                    this.clearSession();
                })
            );
    }

    /**
     * Asks the server who is signed in. Only a clear answer decides that: while the server is starting or the
     * database wakes up, it tries again, and after SESSION_CHECK_TIMEOUT_MS the session becomes 'unavailable'.
     */
    checkAuth(): Observable<boolean> {
        return defer(() => {
            const check = ++this.sessionVersion;
            const isCurrent = () => check === this.sessionVersion;
            const done = this.serverStatus.track();
            this.setSession('checking');

            return this.httpClient.get<UserResponse>(`${environment.apiBaseUrl}${Endpoints.checkAuth}`,
                { context: silentRequest() }
            ).pipe(
                retry({
                    delay: (error, attempt) => canRetryAutomatically(error)
                        ? timer(Math.min(1000 * 2 ** attempt, 10_000))
                        : throwError(() => error)
                }),
                timeout(SESSION_CHECK_TIMEOUT_MS),
                tap(user => {
                    if (isCurrent()) {
                        this._currentUser.set(user);
                        this._isLoggedIn.set(true);
                        this.setSession('signedIn');
                    }
                }),
                catchError(error => {
                    if (isCurrent()) {
                        this.clearSession(isServerNotReady(error) || error instanceof TimeoutError ? 'unavailable' : 'signedOut');
                    }
                    return of(null);
                }),
                // A newer check or a sign-out may have replaced this one: report the state as it is now.
                map(() => this._session() === 'signedIn'),
                finalize(done)
            );
        });
    }

    /**
     * For the route guards: waits until it is clear whether somebody is signed in, and shares the check that is
     * already running. While the server is unavailable it keeps waiting, so "Try again" opens the page.
     */
    async ensureSession(): Promise<boolean> {
        if (this._session() === 'signedIn') return true;
        if (this._session() !== 'checking') {
            this.checkAuth().subscribe();
        }
        this.guardsWaiting.update(count => count + 1);
        try {
            const session = await firstValueFrom(
                this.sessionChanges.pipe(filter(state => state === 'signedIn' || state === 'signedOut'))
            );
            return session === 'signedIn';
        } finally {
            this.guardsWaiting.update(count => count - 1);
        }
    }

    forgotPassword(username: string): Observable<void> {
        return this.httpClient.post<void>(
            `${environment.apiBaseUrl}${Endpoints.forgotPassword}`,
            { username },
            { context: inlineErrors(anonymousRequest()) }
        );
    }

    resetPassword(request: ResetPasswordRequest): Observable<void> {
        return this.httpClient.post<void>(
            `${environment.apiBaseUrl}${Endpoints.resetPassword}`,
            request,
            { context: inlineErrors(anonymousRequest()) }
        );
    }

    /**
     * Refreshes the session. Concurrent callers share one request: the server rotates the
     * refresh token, so a second parallel refresh would present a revoked token and fail.
     */
    refresh(): Observable<boolean> {
        if (this.refreshInFlight$) {
            return this.refreshInFlight$;
        }

        const wasLoggedIn = this._isLoggedIn();
        const version = this.sessionVersion;
        this.refreshInFlight$ = this.httpClient.post(`${environment.apiBaseUrl}${Endpoints.refresh}`, {},
            // No error toast: a failed refresh is handled below. A visitor who never signed in
            // gets a 401 here on every page load, and must not see "Session expired".
            { observe: 'response', context: silentRequest(anonymousRequest()) }
        ).pipe(
            map(response => response.ok),
            // No answer from the server does not end the session; the caller gets the error.
            catchError(error => isServerNotReady(error) ? throwError(() => error) : of(false)),
            tap(success => {
                if (success) {
                    this._isLoggedIn.set(true);
                    return;
                }
                if (version !== this.sessionVersion) {
                    return; // the user signed in or out in the meantime
                }
                this.clearSession();
                if (wasLoggedIn) {
                    this.onSessionExpired();
                }
            }),
            finalize(() => (this.refreshInFlight$ = null)),
            shareReplay({ bufferSize: 1, refCount: false })
        );
        return this.refreshInFlight$;
    }

    changePassword(request: ChangePasswordRequest): Observable<void> {
        return this.httpClient.post<void>(
            `${environment.apiBaseUrl}${Endpoints.changePassword}`,
            request,
            { context: inlineErrors() }
        );
    }

    loginWithRecoveryCode(request: NewDeviceRequest): Observable<LoginResult> {
        return this.httpClient.post<LoginTwoFactorSetupRequired>(
            `${environment.apiBaseUrl}${Endpoints.newDevice2fa}`,
            request,
            { observe: 'response', context: inlineErrors(anonymousRequest()) }
        ).pipe(
            switchMap(response => {
                if (response.status === 202 && response.body?.requiresTwoFactorSetup) {
                    return of({ requiresTwoFactorSetup: true, setupToken: response.body.setupToken } as LoginResult);
                }
                return this.checkAuth().pipe(map(() => ({ success: true } as LoginResult)));
            })
        );
    }

    private clearSession(state: 'signedOut' | 'unavailable' = 'signedOut'): void {
        this._isLoggedIn.set(false);
        this._currentUser.set(null);
        this.setSession(state);
    }

    private setSession(state: SessionState): void {
        this._session.set(state);
        this.sessionChanges.next(state);
    }

    private onSessionExpired(): void {
        this.toastService.show('Session expired. Please log in.', 'warning');
        const returnUrl = this.router.url;
        this.router.navigate([APP_ROUTES.LOGIN], {
            queryParams: returnUrl && returnUrl !== APP_ROUTES.LOGIN ? { returnUrl } : undefined,
        });
    }
}

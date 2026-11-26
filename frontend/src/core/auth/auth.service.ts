import { DestroyRef, Injectable, inject, signal, computed } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap, catchError, finalize, map, of, shareReplay } from 'rxjs';
import { User, UserRole } from '../models/user.model';
import { AuthResponse, AuthState, AuthUserProfile } from '../models/auth.model';
import { ApiService } from '../services/api.service';
import { withErrorHandlingOptions } from '../http/http-context.tokens';

type AuthSyncMessage = { type: 'LOGGED_OUT' };

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly router = inject(Router);
  private readonly apiService = inject(ApiService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly authChannel: BroadcastChannel | null =
    typeof BroadcastChannel !== 'undefined' ? new BroadcastChannel('erp-auth-sync') : null;
  private refreshInFlight$: Observable<AuthResponse> | null = null;

  // In-memory signals for session state (refresh token is managed exclusively via HttpOnly cookie)
  private readonly state = signal<AuthState>({
    user: null,
    token: null,
    isAuthenticated: false
  });

  constructor() {
    if (this.authChannel) {
      this.authChannel.onmessage = (event: MessageEvent<AuthSyncMessage>) => {
        if (event.data?.type === 'LOGGED_OUT') {
          this.clearLocalSession(false);
        }
      };

      this.destroyRef.onDestroy(() => {
        this.authChannel?.close();
      });
    }
  }

  // Selectors
  readonly currentUser = computed(() => this.state().user);
  readonly token = computed(() => this.state().token);
  readonly isAuthenticated = computed(() => this.state().isAuthenticated);
  readonly userRoles = computed(() => {
    const user = this.state().user;
    if (!user) return [];
    if (user.roles?.length) return user.roles;
    return user.role ? [user.role] : [];
  });

  private mapProfileToUser(
    rawUser: AuthUserProfile | User | undefined
  ): User | null {
    if (rawUser && 'roles' in rawUser && Array.isArray(rawUser.roles)) {
      const fullName = rawUser.fullName?.trim() ?? '';
      const spaceIdx = fullName.indexOf(' ');
      const firstName = spaceIdx > 0 ? fullName.slice(0, spaceIdx) : fullName || (rawUser.email.split('@')[0] ?? 'User');
      const lastName = spaceIdx > 0 ? fullName.slice(spaceIdx + 1).trim() : '';
      const roles = rawUser.roles;
      return {
        id: String(rawUser.id),
        email: rawUser.email,
        firstName,
        lastName,
        fullName,
        role: (roles[0] ?? '') as UserRole,
        roles,
        permissions: rawUser.permissions ?? [],
        isActive: rawUser.isActive
      };
    }

    return null;
  }

  login(credentials: Record<string, string>): Observable<AuthResponse> {
    return this.apiService.create<Record<string, string>, AuthResponse>('auth/login', credentials, undefined, true)
      .pipe(
        tap(response => {
          const token = response.accessToken || '';
          if (!token) return;
          const user = this.mapProfileToUser(response.user);
          if (user) {
            this.setSession(user, token);
          }
        })
      );
  }

  refreshAccessToken(): Observable<AuthResponse> {
    if (this.refreshInFlight$) {
      return this.refreshInFlight$;
    }

    this.refreshInFlight$ = this.performRefreshRequest().pipe(
      shareReplay(1),
      finalize(() => {
        this.refreshInFlight$ = null;
      })
    );

    return this.refreshInFlight$;
  }

  private performRefreshRequest(): Observable<AuthResponse> {
    return this.apiService.create<Record<string, never>, AuthResponse>(
      'auth/refresh',
      {},
      withErrorHandlingOptions({ skipGlobalNotification: true }),
      true
    ).pipe(
      tap(response => {
        const token = response.accessToken || '';
        if (!token) return;
        const user = this.mapProfileToUser(response.user);
        if (user) {
          this.setSession(user, token);
        }
      })
    );
  }

  initializeSession(): Observable<void> {
    return this.refreshAccessToken().pipe(
      catchError(() => of(undefined)),
      map(() => undefined)
    );
  }

  setSession(user: User, token: string): void {
    this.state.set({
      user,
      token,
      isAuthenticated: !!token && !!user
    });
  }

  logout(): void {
    this.apiService.create<Record<string, never>, void>(
      'auth/logout',
      {},
      withErrorHandlingOptions({ skipGlobalNotification: true }),
      true
    )
      .pipe(
        catchError(() => of(undefined)),
        finalize(() => this.clearLocalSession(true))
      )
      .subscribe();
  }

  private clearLocalSession(broadcast = false): void {
    this.state.set({
      user: null,
      token: null,
      isAuthenticated: false
    });
    if (broadcast) {
      this.authChannel?.postMessage({ type: 'LOGGED_OUT' } satisfies AuthSyncMessage);
    }
    if (broadcast || !this.router.url.startsWith('/auth')) {
      this.router.navigate(['/auth/login']);
    }
  }

  hasRole(role: string): boolean {
    return this.userRoles().includes(role);
  }

  hasPermission(permission: string): boolean {
    const user = this.currentUser();
    if (!user) return false;
    if (this.hasRole('Administrator')) return true;
    return user.permissions?.includes(permission) ?? false;
  }

  hasAnyPermission(permissions: string[]): boolean {
    if (!permissions.length) return true;
    const user = this.currentUser();
    if (!user) return false;
    if (this.hasRole('Administrator')) return true;
    return permissions.some(p => user.permissions?.includes(p));
  }
}

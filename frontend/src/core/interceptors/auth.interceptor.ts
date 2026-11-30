import { HttpErrorResponse, HttpEvent, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, catchError, filter, finalize, switchMap, take, throwError } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { APP_CONFIG } from '../config/app-config.token';
import { IS_AUTH_RETRY } from '../http/http-context.tokens';

const NON_REFRESHABLE_AUTH_PATHS = [
  '/auth/login',
  '/auth/refresh',
  '/auth/logout',
  '/auth/forgot-password',
  '/auth/reset-password'
];

@Injectable({
  providedIn: 'root'
})
export class AuthRefreshCoordinator {
  private isRefreshing = false;
  private refreshTokenSubject = new BehaviorSubject<string | null>(null);

  reset(): void {
    this.isRefreshing = false;
    this.refreshTokenSubject = new BehaviorSubject<string | null>(null);
  }

  refreshOrQueue(
    authService: AuthService,
    originalError: HttpErrorResponse,
    retryWithToken: (token: string) => Observable<HttpEvent<unknown>>
  ): Observable<HttpEvent<unknown>> {
    if (!this.isRefreshing) {
      this.isRefreshing = true;
      this.refreshTokenSubject.next(null);

      return authService.refreshAccessToken().pipe(
        catchError(refreshErr => {
          this.failAndReset(authService, refreshErr);
          return throwError(() => refreshErr);
        }),
        switchMap(res => {
          const newToken = res?.accessToken || '';
          if (newToken) {
            this.isRefreshing = false;
            this.refreshTokenSubject.next(newToken);
            return retryWithToken(newToken);
          }

          this.failAndReset(authService, originalError);
          return throwError(() => originalError);
        }),
        finalize(() => {
          this.isRefreshing = false;
        })
      );
    }

    return this.refreshTokenSubject.pipe(
      filter((newToken): newToken is string => newToken !== null),
      take(1),
      switchMap(newToken => retryWithToken(newToken))
    );
  }

  private failAndReset(authService: AuthService, err: unknown): void {
    this.isRefreshing = false;
    this.refreshTokenSubject.error(err);
    this.refreshTokenSubject = new BehaviorSubject<string | null>(null);
    authService.logout();
  }
}

function isNonRefreshableAuthEndpoint(url: string): boolean {
  const path = url.split('?')[0].toLowerCase();
  return NON_REFRESHABLE_AUTH_PATHS.some(segment => path.endsWith(segment));
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const config = inject(APP_CONFIG);
  const coordinator = inject(AuthRefreshCoordinator);
  const token = authService.token();

  const isApiRequest = req.url.startsWith(config.apiUrl) || req.url.startsWith('/api');
  const isAuthEndpoint = req.url.includes('/auth/');
  const skipRefreshForEndpoint = isNonRefreshableAuthEndpoint(req.url);

  let authReq = req;
  const setHeaders = isApiRequest && token && !req.headers.has('Authorization')
    ? { Authorization: `Bearer ${token}` }
    : undefined;

  if (setHeaders || isAuthEndpoint) {
    authReq = req.clone({
      ...(setHeaders ? { setHeaders } : {}),
      ...(isAuthEndpoint ? { withCredentials: true } : {})
    });
  }

  return next(authReq).pipe(
    catchError((error: HttpErrorResponse) => {
      // 403 Forbidden must NEVER trigger token refresh or logout
      if (error.status !== 401) {
        return throwError(() => error);
      }

      const isAlreadyRetried = req.context.get(IS_AUTH_RETRY);

      if (!isApiRequest || skipRefreshForEndpoint || isAlreadyRetried) {
        if (isApiRequest && !skipRefreshForEndpoint) {
          authService.logout();
        }
        return throwError(() => error);
      }

      return coordinator.refreshOrQueue(authService, error, newToken => {
        const retryReq = req.clone({
          context: req.context.set(IS_AUTH_RETRY, true),
          setHeaders: {
            Authorization: `Bearer ${newToken}`
          }
        });
        return next(retryReq);
      });
    })
  );
};

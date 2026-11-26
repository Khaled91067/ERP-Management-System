import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { authGuard } from './auth.guard';
import { AuthService } from '../auth/auth.service';

describe('authGuard', () => {
  let router: Router;
  let isAuthenticated = false;

  beforeEach(() => {
    isAuthenticated = false;

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            isAuthenticated: () => isAuthenticated
          }
        }
      ]
    });

    router = TestBed.inject(Router);
  });

  it('allows navigation when user is authenticated', () => {
    isAuthenticated = true;

    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/admin/orders' } as RouterStateSnapshot)
    );

    expect(result).toBe(true);
  });

  it('redirects unauthenticated users to /auth/login with returnUrl query param', () => {
    isAuthenticated = false;

    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/admin/orders?page=2' } as RouterStateSnapshot)
    );

    expect(result instanceof UrlTree).toBe(true);
    expect(router.serializeUrl(result as UrlTree)).toBe('/auth/login?returnUrl=%2Fadmin%2Forders%3Fpage%3D2');
  });
});

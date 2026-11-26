import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { permissionGuard } from './permission.guard';
import { AuthService } from '../auth/auth.service';

describe('permissionGuard', () => {
  let router: Router;
  let isAuthenticated = false;
  let grantedPermissions: string[] = [];

  beforeEach(() => {
    isAuthenticated = false;
    grantedPermissions = [];

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            isAuthenticated: () => isAuthenticated,
            hasAnyPermission: (required: string[]) =>
              !required.length || required.some(p => grantedPermissions.includes(p))
          }
        }
      ]
    });

    router = TestBed.inject(Router);
  });

  it('redirects unauthenticated users to /auth/login with returnUrl', () => {
    isAuthenticated = false;
    const guard = permissionGuard('Orders.Read');

    const result = TestBed.runInInjectionContext(() =>
      guard({} as ActivatedRouteSnapshot, { url: '/admin/orders' } as RouterStateSnapshot)
    );

    expect(result instanceof UrlTree).toBe(true);
    expect(router.serializeUrl(result as UrlTree)).toBe('/auth/login?returnUrl=%2Fadmin%2Forders');
  });

  it('allows navigation when authenticated user holds at least one required permission', () => {
    isAuthenticated = true;
    grantedPermissions = ['PurchaseOrders.Approve'];
    const guard = permissionGuard('PurchaseOrders.Write', 'PurchaseOrders.Approve');

    const result = TestBed.runInInjectionContext(() =>
      guard({} as ActivatedRouteSnapshot, { url: '/admin/purchase-orders' } as RouterStateSnapshot)
    );

    expect(result).toBe(true);
  });

  it('redirects authenticated users lacking required permissions to /admin/dashboard', () => {
    isAuthenticated = true;
    grantedPermissions = ['Orders.Read'];
    const guard = permissionGuard('Users.Read');

    const result = TestBed.runInInjectionContext(() =>
      guard({} as ActivatedRouteSnapshot, { url: '/admin/users' } as RouterStateSnapshot)
    );

    expect(result instanceof UrlTree).toBe(true);
    expect(router.serializeUrl(result as UrlTree)).toBe('/admin/dashboard');
  });
});

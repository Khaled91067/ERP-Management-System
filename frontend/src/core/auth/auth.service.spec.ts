import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { APP_CONFIG } from '@core/config/app-config.token';
import { AuthService } from './auth.service';
import { AuthResponse } from '../models/auth.model';

class MockBroadcastChannel {
  static instances: MockBroadcastChannel[] = [];
  onmessage: ((event: MessageEvent) => void) | null = null;
  postedMessages: unknown[] = [];

  constructor(public readonly name: string) {
    MockBroadcastChannel.instances.push(this);
  }

  postMessage(message: unknown): void {
    this.postedMessages.push(message);
  }

  close(): void {
    // noop
  }

  emitIncoming(data: unknown): void {
    this.onmessage?.({ data } as MessageEvent);
  }
}

describe('AuthService token refresh & session lifecycle', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let routerMock: { url: string; navigate: ReturnType<typeof vi.fn> };
  let originalBroadcastChannel: typeof BroadcastChannel | undefined;

  const sampleProfile = {
    id: 1,
    fullName: 'Admin User',
    email: 'admin@erpco.com',
    isActive: true,
    roles: ['Administrator'],
    permissions: ['Orders.Read']
  };

  beforeEach(() => {
    MockBroadcastChannel.instances = [];
    originalBroadcastChannel = globalThis.BroadcastChannel;
    (globalThis as Record<string, unknown>)['BroadcastChannel'] = MockBroadcastChannel;

    routerMock = {
      url: '/admin/dashboard',
      navigate: vi.fn()
    };

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: '/api', defaultLanguage: 'en' } },
        { provide: Router, useValue: routerMock }
      ]
    });

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock?.verify();
    if (originalBroadcastChannel) {
      globalThis.BroadcastChannel = originalBroadcastChannel;
    } else {
      delete (globalThis as Record<string, unknown>)['BroadcastChannel'];
    }
  });

  it('calls POST /api/auth/refresh with withCredentials and updates session state', () => {
    let result: AuthResponse | undefined;
    service.refreshAccessToken().subscribe(res => {
      result = res;
    });

    const req = httpMock.expectOne('/api/auth/refresh');
    expect(req.request.withCredentials).toBe(true);
    req.flush({
      accessToken: 'rotated-jwt',
      user: sampleProfile
    });

    expect(result?.accessToken).toBe('rotated-jwt');
    expect(service.token()).toBe('rotated-jwt');
    expect(service.isAuthenticated()).toBe(true);
    expect(service.currentUser()?.email).toBe('admin@erpco.com');
  });

  it('deduplicates concurrent refreshAccessToken() calls via shareReplay(1) and resets after completion', () => {
    let firstResult: AuthResponse | undefined;
    let secondResult: AuthResponse | undefined;

    service.refreshAccessToken().subscribe(res => {
      firstResult = res;
    });
    service.refreshAccessToken().subscribe(res => {
      secondResult = res;
    });

    const req = httpMock.expectOne('/api/auth/refresh');
    expect(req.request.withCredentials).toBe(true);
    req.flush({
      accessToken: 'shared-jwt',
      user: sampleProfile
    });

    expect(firstResult?.accessToken).toBe('shared-jwt');
    expect(secondResult?.accessToken).toBe('shared-jwt');
    expect(service.token()).toBe('shared-jwt');

    // A subsequent call after finalize issues a fresh HTTP request
    let thirdResult: AuthResponse | undefined;
    service.refreshAccessToken().subscribe(res => {
      thirdResult = res;
    });

    const nextReq = httpMock.expectOne('/api/auth/refresh');
    nextReq.flush({
      accessToken: 'next-jwt',
      user: sampleProfile
    });
    expect(thirdResult?.accessToken).toBe('next-jwt');
  });

  it('sends POST /api/auth/logout with withCredentials and broadcasts LOGGED_OUT', () => {
    service.logout();

    const req = httpMock.expectOne('/api/auth/logout');
    expect(req.request.withCredentials).toBe(true);
    req.flush({ message: 'Logged out successfully.' });

    expect(MockBroadcastChannel.instances[0].postedMessages).toContainEqual({ type: 'LOGGED_OUT' });
    expect(routerMock.navigate).toHaveBeenCalledWith(['/auth/login']);
  });

  it('clears local session and navigates to login when receiving LOGGED_OUT from another tab', () => {
    MockBroadcastChannel.instances[0].emitIncoming({ type: 'LOGGED_OUT' });

    expect(service.isAuthenticated()).toBe(false);
    expect(service.token()).toBeNull();
    expect(routerMock.navigate).toHaveBeenCalledWith(['/auth/login']);
  });
});

import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { ApiService } from './api.service';
import { withErrorHandlingOptions } from '@core/http/http-context.tokens';
import { PaginatedResult } from '@core/models/api-response.model';

export interface AppNotification {
  id: number;
  type: 'LowStock' | 'PurchaseOrderApproved' | 'PurchaseOrderReceived' | 'InvoiceOverdue' | string;
  title: string;
  message: string;
  actionRoute?: string | null;
  referenceKey?: string | null;
  isRead: boolean;
  readAt?: string | null;
  createdAt: string;
}

const POLL_INTERVAL_MS = 45_000;

@Injectable({
  providedIn: 'root'
})
export class NotificationsService {
  private readonly apiService = inject(ApiService);
  private readonly endpoint = 'notifications';

  readonly unreadCount = signal(0);
  readonly notifications = signal<AppNotification[]>([]);
  readonly loading = signal(false);

  private pollTimerId: ReturnType<typeof setInterval> | null = null;
  private readonly pageSize = 20;

  startPolling(): void {
    this.stopPolling();
    this.refreshUnreadCount();
    this.pollTimerId = setInterval(() => {
      this.refreshUnreadCount();
    }, POLL_INTERVAL_MS);
  }

  stopPolling(): void {
    if (this.pollTimerId !== null) {
      clearInterval(this.pollTimerId);
      this.pollTimerId = null;
    }
  }

  reset(): void {
    this.stopPolling();
    this.unreadCount.set(0);
    this.notifications.set([]);
    this.loading.set(false);
  }

  refreshUnreadCount(): void {
    this.apiService
      .getById<{ count: number }>(
        this.endpoint,
        'unread-count',
        withErrorHandlingOptions({ skipGlobalNotification: true })
      )
      .subscribe({
        next: (res) => this.unreadCount.set(res?.count ?? 0),
        error: () => {
          // Silent failure during background polling
        }
      });
  }

  loadNotifications(page = 1): void {
    this.loading.set(true);

    this.apiService
      .getAll<AppNotification>(
        this.endpoint,
        { page, pageSize: this.pageSize },
        withErrorHandlingOptions({ skipGlobalNotification: true })
      )
      .subscribe({
        next: (res: PaginatedResult<AppNotification>) => {
          const items = res.items ?? [];
          if (page === 1) {
            this.notifications.set(items);
          } else {
            this.notifications.update(existing => [...existing, ...items]);
          }
          this.loading.set(false);
        },
        error: () => {
          this.loading.set(false);
        }
      });
  }

  markAsRead(id: number): Observable<void> {
    return this.apiService.patch<Record<string, never>, void>(this.endpoint, id, 'read', {}).pipe(
      tap(() => {
        const current = this.notifications().find(n => n.id === id);
        if (current && !current.isRead) {
          this.unreadCount.update(c => Math.max(0, c - 1));
        }
        this.notifications.update(list =>
          list.map(item =>
            item.id === id
              ? { ...item, isRead: true, readAt: item.readAt ?? new Date().toISOString() }
              : item
          )
        );
      })
    );
  }

  markAllAsRead(): Observable<{ markedCount: number }> {
    return this.apiService
      .patch<Record<string, never>, { markedCount: number }>(this.endpoint, 'read-all', '', {})
      .pipe(
        tap(() => {
          this.unreadCount.set(0);
          const nowIso = new Date().toISOString();
          this.notifications.update(list =>
            list.map(item => ({ ...item, isRead: true, readAt: item.readAt ?? nowIso }))
          );
        })
      );
  }
}

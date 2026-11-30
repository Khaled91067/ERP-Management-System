import { Component, DestroyRef, computed, effect, inject, output, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ConnectedPosition, OverlayModule } from '@angular/cdk/overlay';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { AuthService } from '@core/auth/auth.service';
import { TranslationService } from '@core/i18n/translation.service';
import { AppNotification, NotificationsService } from '@core/services/notifications.service';
import { TranslatePipe } from '@shared/pipes/translate.pipe';

@Component({
  selector: 'app-header',
  imports: [
    OverlayModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
    TranslatePipe
  ],
  templateUrl: './header.component.html',
  styleUrl: './header.component.scss',
  host: {
    '(document:keydown.escape)': 'onEscapeKey()'
  }
})
export class HeaderComponent {
  readonly authService = inject(AuthService);
  readonly i18n = inject(TranslationService);
  readonly notificationsService = inject(NotificationsService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly toggleSidebar = output<void>();

  readonly isNotificationsOpen = signal(false);
  readonly activeFilter = signal<'all' | 'unread'>('all');

  readonly overlayPositions: ConnectedPosition[] = [
    { originX: 'end', originY: 'bottom', overlayX: 'end', overlayY: 'top', offsetY: 8 },
    { originX: 'start', originY: 'bottom', overlayX: 'start', overlayY: 'top', offsetY: 8 },
    { originX: 'center', originY: 'bottom', overlayX: 'center', overlayY: 'top', offsetY: 8 }
  ];

  readonly badgeLabel = computed(() => {
    const count = this.notificationsService.unreadCount();
    return count > 99 ? '99+' : String(count);
  });

  readonly displayedNotifications = computed(() => {
    const items = this.notificationsService.notifications();
    return this.activeFilter() === 'unread' ? items.filter(n => !n.isRead) : items;
  });

  constructor() {
    effect(() => {
      if (this.authService.isAuthenticated()) {
        this.notificationsService.startPolling();
      } else {
        this.isNotificationsOpen.set(false);
        this.notificationsService.reset();
      }
    });

    this.destroyRef.onDestroy(() => {
      this.notificationsService.stopPolling();
    });
  }

  onEscapeKey(): void {
    if (this.isNotificationsOpen()) {
      this.closeNotifications();
    }
  }

  getUserInitials(user: { firstName?: string; lastName?: string }): string {
    const first = user.firstName ? user.firstName.charAt(0).toUpperCase() : '';
    const last = user.lastName ? user.lastName.charAt(0).toUpperCase() : '';
    return first + last || 'U';
  }

  toggleLanguage(): void {
    this.i18n.toggleLanguage();
  }

  toggleNotifications(): void {
    const nextOpen = !this.isNotificationsOpen();
    this.isNotificationsOpen.set(nextOpen);
    if (nextOpen) {
      this.notificationsService.refreshUnreadCount();
      this.notificationsService.loadNotifications(1);
    }
  }

  closeNotifications(): void {
    this.isNotificationsOpen.set(false);
  }

  setFilter(filter: 'all' | 'unread'): void {
    this.activeFilter.set(filter);
  }

  onNotificationClick(notification: AppNotification): void {
    this.closeNotifications();

    const navigate = () => {
      if (notification.actionRoute) {
        const normalized = notification.actionRoute.startsWith('/admin')
          ? notification.actionRoute
          : `/admin${notification.actionRoute.startsWith('/') ? '' : '/'}${notification.actionRoute}`;
        this.router.navigateByUrl(normalized);
      }
    };

    if (!notification.isRead) {
      this.notificationsService.markAsRead(notification.id).subscribe({
        next: () => navigate(),
        error: () => navigate()
      });
    } else {
      navigate();
    }
  }

  markAllAsRead(): void {
    if (this.notificationsService.unreadCount() === 0) {
      return;
    }
    this.notificationsService.markAllAsRead().subscribe();
  }

  getNotificationIcon(type: string): string {
    switch (type) {
      case 'LowStock':
        return 'inventory_2';
      case 'PurchaseOrderApproved':
        return 'check_circle';
      case 'PurchaseOrderReceived':
        return 'local_shipping';
      case 'InvoiceOverdue':
        return 'warning';
      case 'WebhookDisabled':
        return 'link_off';
      default:
        return 'notifications';
    }
  }

  formatRelativeTime(isoDate: string): string {
    const timestamp = new Date(isoDate).getTime();
    if (Number.isNaN(timestamp)) {
      return '';
    }

    const diffSeconds = Math.max(0, Math.floor((Date.now() - timestamp) / 1000));
    if (diffSeconds < 60) {
      return this.i18n.translate('notifications.justNow');
    }

    const diffMinutes = Math.floor(diffSeconds / 60);
    if (diffMinutes < 60) {
      return this.i18n.translate('notifications.minutesAgo', { count: diffMinutes });
    }

    const diffHours = Math.floor(diffMinutes / 60);
    if (diffHours < 24) {
      return this.i18n.translate('notifications.hoursAgo', { count: diffHours });
    }

    const diffDays = Math.floor(diffHours / 24);
    return this.i18n.translate('notifications.daysAgo', { count: diffDays });
  }
}

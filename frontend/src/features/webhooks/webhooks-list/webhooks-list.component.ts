import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDialog } from '@angular/material/dialog';
import { NotificationService } from '@core/services/notification.service';
import { TranslationService } from '@core/i18n/translation.service';
import { PageHeaderComponent } from '@shared/components/page-header/page-header.component';
import { StatusBadgeComponent } from '@shared/components/status-badge/status-badge.component';
import { ConfirmationDialogComponent } from '@shared/components/confirmation-dialog/confirmation-dialog.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { WebhookEndpoint } from '../models/webhook.model';
import { WebhooksService } from '../webhooks.service';
import {
  WebhookFormDialogComponent,
  WebhookFormDialogResult
} from '../webhook-form-dialog/webhook-form-dialog.component';
import { WebhookSecretDialogComponent } from '../webhook-secret-dialog/webhook-secret-dialog.component';
import { WebhookDeliveriesDialogComponent } from '../webhook-deliveries-dialog/webhook-deliveries-dialog.component';

@Component({
  selector: 'app-webhooks-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    MatTableModule,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    MatProgressSpinnerModule,
    PageHeaderComponent,
    StatusBadgeComponent,
    TranslatePipe
  ],
  templateUrl: './webhooks-list.component.html',
  styleUrl: './webhooks-list.component.scss'
})
export class WebhooksListComponent implements OnInit {
  private readonly webhooksService = inject(WebhooksService);
  private readonly notification = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);
  readonly i18n = inject(TranslationService);

  readonly columns = ['url', 'events', 'status', 'failures', 'actions'];
  readonly endpoints = signal<WebhookEndpoint[]>([]);
  readonly isLoading = signal(false);
  readonly busyEndpointId = signal<number | null>(null);

  ngOnInit(): void {
    this.loadEndpoints();
  }

  loadEndpoints(): void {
    this.isLoading.set(true);
    this.webhooksService
      .getEndpoints()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: list => {
          this.endpoints.set(list);
          this.isLoading.set(false);
        },
        error: () => {
          this.isLoading.set(false);
        }
      });
  }

  openCreateDialog(): void {
    const ref = this.dialog.open<WebhookFormDialogComponent, { endpoint?: WebhookEndpoint }, WebhookFormDialogResult>(
      WebhookFormDialogComponent,
      {
        width: '540px',
        maxWidth: '95vw',
        data: {}
      }
    );

    ref.afterClosed().pipe(takeUntilDestroyed(this.destroyRef)).subscribe(result => {
      if (!result) {
        return;
      }

      this.webhooksService
        .createEndpoint({
          url: result.url,
          description: result.description,
          eventTypes: result.eventTypes,
          isEnabled: result.isEnabled
        })
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: response => {
            this.notification.success(this.i18n.translate('webhooks.createdSuccess'));
            this.loadEndpoints();
            this.showSecretDialog(response.endpoint.url, response.signingSecret);
          }
        });
    });
  }

  openEditDialog(endpoint: WebhookEndpoint): void {
    const ref = this.dialog.open<WebhookFormDialogComponent, { endpoint?: WebhookEndpoint }, WebhookFormDialogResult>(
      WebhookFormDialogComponent,
      {
        width: '540px',
        maxWidth: '95vw',
        data: { endpoint }
      }
    );

    ref.afterClosed().pipe(takeUntilDestroyed(this.destroyRef)).subscribe(result => {
      if (!result) {
        return;
      }

      this.webhooksService
        .updateEndpoint(endpoint.id, {
          url: result.url,
          description: result.description,
          eventTypes: result.eventTypes,
          isEnabled: result.isEnabled,
          rowVersion: result.rowVersion
        })
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.notification.success(this.i18n.translate('webhooks.updatedSuccess'));
            this.loadEndpoints();
          }
        });
    });
  }

  openDeliveriesDialog(endpoint: WebhookEndpoint): void {
    this.dialog.open(WebhookDeliveriesDialogComponent, {
      width: '880px',
      maxWidth: '95vw',
      data: { endpoint }
    });
  }

  sendTest(endpoint: WebhookEndpoint): void {
    this.busyEndpointId.set(endpoint.id);
    this.webhooksService
      .sendTest(endpoint.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busyEndpointId.set(null);
          this.notification.success(this.i18n.translate('webhooks.testQueued'));
        },
        error: () => {
          this.busyEndpointId.set(null);
        }
      });
  }

  confirmRotateSecret(endpoint: WebhookEndpoint): void {
    const ref = this.dialog.open(ConfirmationDialogComponent, {
      width: '440px',
      maxWidth: '95vw',
      data: {
        title: this.i18n.translate('webhooks.rotateConfirmTitle'),
        message: this.i18n.translate('webhooks.rotateConfirmMessage', { url: endpoint.url }),
        confirmText: this.i18n.translate('webhooks.rotateSecret'),
        cancelText: this.i18n.translate('common.cancel'),
        type: 'warning'
      }
    });

    ref.afterClosed().pipe(takeUntilDestroyed(this.destroyRef)).subscribe(confirmed => {
      if (!confirmed) {
        return;
      }

      this.busyEndpointId.set(endpoint.id);
      this.webhooksService
        .rotateSecret(endpoint.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: res => {
            this.busyEndpointId.set(null);
            this.notification.success(this.i18n.translate('webhooks.secretRotated'));
            this.loadEndpoints();
            this.showSecretDialog(endpoint.url, res.signingSecret);
          },
          error: () => {
            this.busyEndpointId.set(null);
          }
        });
    });
  }

  confirmDelete(endpoint: WebhookEndpoint): void {
    const ref = this.dialog.open(ConfirmationDialogComponent, {
      width: '440px',
      maxWidth: '95vw',
      data: {
        title: this.i18n.translate('webhooks.deleteTitle'),
        message: this.i18n.translate('webhooks.deleteMessage', { url: endpoint.url }),
        confirmText: this.i18n.translate('common.delete'),
        cancelText: this.i18n.translate('common.cancel'),
        type: 'danger'
      }
    });

    ref.afterClosed().pipe(takeUntilDestroyed(this.destroyRef)).subscribe(confirmed => {
      if (!confirmed) {
        return;
      }

      this.busyEndpointId.set(endpoint.id);
      this.webhooksService
        .deleteEndpoint(endpoint.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.busyEndpointId.set(null);
            this.notification.success(this.i18n.translate('webhooks.deletedSuccess'));
            this.loadEndpoints();
          },
          error: () => {
            this.busyEndpointId.set(null);
          }
        });
    });
  }

  private showSecretDialog(url: string, signingSecret: string): void {
    this.dialog.open(WebhookSecretDialogComponent, {
      width: '540px',
      maxWidth: '95vw',
      disableClose: true,
      data: { url, signingSecret }
    });
  }
}

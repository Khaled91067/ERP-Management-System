import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatTableModule } from '@angular/material/table';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { NotificationService } from '@core/services/notification.service';
import { TranslationService } from '@core/i18n/translation.service';
import { StatusBadgeComponent } from '@shared/components/status-badge/status-badge.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { WebhookDelivery, WebhookEndpoint } from '../models/webhook.model';
import { WebhooksService } from '../webhooks.service';

export interface WebhookDeliveriesDialogData {
  endpoint: WebhookEndpoint;
}

@Component({
  selector: 'app-webhook-deliveries-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DatePipe,
    MatDialogModule,
    MatTableModule,
    MatPaginatorModule,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    MatProgressSpinnerModule,
    StatusBadgeComponent,
    TranslatePipe
  ],
  template: `
    <div class="dialog-header">
      <div>
        <h2 mat-dialog-title>{{ 'webhooks.deliveriesTitle' | translate }}</h2>
        <p class="endpoint-subtitle">{{ data.endpoint.url }}</p>
      </div>
      <button
        mat-icon-button
        type="button"
        [attr.aria-label]="'common.retry' | translate"
        [matTooltip]="'common.retry' | translate"
        (click)="loadDeliveries()">
        <mat-icon>refresh</mat-icon>
      </button>
    </div>

    <mat-dialog-content class="deliveries-content">
      @if (isLoading()) {
        <div class="loading-box">
          <mat-spinner diameter="32"></mat-spinner>
          <span>{{ 'webhooks.loadingDeliveries' | translate }}</span>
        </div>
      } @else if (deliveries().length === 0) {
        <div class="empty-box">
          <mat-icon>history</mat-icon>
          <span>{{ 'webhooks.noDeliveries' | translate }}</span>
        </div>
      } @else {
        <div class="table-scroll">
          <table mat-table [dataSource]="deliveries()" class="deliveries-table">
            <ng-container matColumnDef="eventType">
              <th mat-header-cell *matHeaderCellDef>{{ 'webhooks.eventType' | translate }}</th>
              <td mat-cell *matCellDef="let d">
                <div class="event-cell">
                  <span class="event-name">{{ ('webhooks.eventLabels.' + d.eventType) | translate }}</span>
                  <code class="event-id">{{ d.eventId }}</code>
                </div>
              </td>
            </ng-container>

            <ng-container matColumnDef="status">
              <th mat-header-cell *matHeaderCellDef>{{ 'common.status' | translate }}</th>
              <td mat-cell *matCellDef="let d">
                <app-status-badge [status]="d.status" />
              </td>
            </ng-container>

            <ng-container matColumnDef="httpCode">
              <th mat-header-cell *matHeaderCellDef>{{ 'webhooks.httpCode' | translate }}</th>
              <td mat-cell *matCellDef="let d">
                {{ d.lastResponseCode ?? '—' }}
              </td>
            </ng-container>

            <ng-container matColumnDef="attempts">
              <th mat-header-cell *matHeaderCellDef>{{ 'webhooks.attempts' | translate }}</th>
              <td mat-cell *matCellDef="let d">
                {{ d.attemptCount }} / {{ d.maxAttempts }}
              </td>
            </ng-container>

            <ng-container matColumnDef="createdAt">
              <th mat-header-cell *matHeaderCellDef>{{ 'webhooks.createdAt' | translate }}</th>
              <td mat-cell *matCellDef="let d">
                {{ d.createdAt | date:'short' }}
              </td>
            </ng-container>

            <ng-container matColumnDef="lastError">
              <th mat-header-cell *matHeaderCellDef>{{ 'webhooks.lastError' | translate }}</th>
              <td mat-cell *matCellDef="let d" class="error-cell" [matTooltip]="d.lastError || ''">
                {{ d.lastError || '—' }}
              </td>
            </ng-container>

            <ng-container matColumnDef="actions">
              <th mat-header-cell *matHeaderCellDef>{{ 'common.actions' | translate }}</th>
              <td mat-cell *matCellDef="let d">
                @if (d.status === 'Failed' || d.status === 'Retrying') {
                  <button
                    mat-stroked-button
                    color="primary"
                    type="button"
                    [disabled]="retryingId() === d.id"
                    (click)="retry(d)">
                    <mat-icon>replay</mat-icon>
                    {{ 'common.retry' | translate }}
                  </button>
                }
              </td>
            </ng-container>

            <tr mat-header-row *matHeaderRowDef="columns"></tr>
            <tr mat-row *matRowDef="let row; columns: columns;"></tr>
          </table>
        </div>

        <mat-paginator
          [length]="totalItems()"
          [pageSize]="pageSize()"
          [pageIndex]="pageIndex()"
          [pageSizeOptions]="[10, 20, 50]"
          (page)="onPageChange($event)">
        </mat-paginator>
      }
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-flat-button color="primary" type="button" (click)="dialogRef.close()">
        {{ 'common.close' | translate }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .dialog-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding-inline-end: 16px;
      gap: 8px;
    }
    .dialog-header > div {
      min-width: 0;
      flex: 1;
    }
    .endpoint-subtitle {
      margin: -12px 24px 8px;
      font-size: 0.85rem;
      color: var(--text-secondary, #64748b);
      word-break: break-all;
    }
    .deliveries-content {
      width: min(760px, 90vw);
      max-width: 100%;
    }
    .loading-box, .empty-box {
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 12px;
      padding: 40px 16px;
      color: var(--text-secondary, #64748b);
    }
    .table-scroll {
      overflow-x: auto;
    }
    .deliveries-table {
      width: 100%;
    }
    .event-cell {
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: 6px 0;
    }
    .event-name {
      font-weight: 500;
    }
    .event-id {
      font-size: 0.75rem;
      color: var(--text-secondary, #64748b);
    }
    .error-cell {
      max-width: 220px;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
      color: #b91c1c;
      font-size: 0.82rem;
    }
  `]
})
export class WebhookDeliveriesDialogComponent implements OnInit {
  readonly dialogRef = inject(MatDialogRef<WebhookDeliveriesDialogComponent>);
  readonly data = inject<WebhookDeliveriesDialogData>(MAT_DIALOG_DATA);
  private readonly webhooksService = inject(WebhooksService);
  private readonly notification = inject(NotificationService);
  private readonly i18n = inject(TranslationService);
  private readonly destroyRef = inject(DestroyRef);

  readonly columns = ['eventType', 'status', 'httpCode', 'attempts', 'createdAt', 'lastError', 'actions'];
  readonly deliveries = signal<WebhookDelivery[]>([]);
  readonly totalItems = signal(0);
  readonly pageIndex = signal(0);
  readonly pageSize = signal(20);
  readonly isLoading = signal(false);
  readonly retryingId = signal<number | null>(null);

  ngOnInit(): void {
    this.loadDeliveries();
  }

  loadDeliveries(): void {
    this.isLoading.set(true);
    this.webhooksService
      .getDeliveries(this.data.endpoint.id, this.pageIndex() + 1, this.pageSize())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.deliveries.set(res.items);
          this.totalItems.set(res.total);
          this.isLoading.set(false);
        },
        error: () => {
          this.isLoading.set(false);
        }
      });
  }

  onPageChange(event: PageEvent): void {
    this.pageIndex.set(event.pageIndex);
    this.pageSize.set(event.pageSize);
    this.loadDeliveries();
  }

  retry(delivery: WebhookDelivery): void {
    this.retryingId.set(delivery.id);
    this.webhooksService
      .retryDelivery(delivery.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.retryingId.set(null);
          this.notification.success(this.i18n.translate('webhooks.retryQueued'));
          this.loadDeliveries();
        },
        error: () => {
          this.retryingId.set(null);
        }
      });
  }
}

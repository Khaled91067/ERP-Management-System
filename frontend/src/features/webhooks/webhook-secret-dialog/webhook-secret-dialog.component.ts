import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { NotificationService } from '@core/services/notification.service';
import { TranslationService } from '@core/i18n/translation.service';
import { TranslatePipe } from '@shared/pipes/translate.pipe';

export interface WebhookSecretDialogData {
  url: string;
  signingSecret: string;
}

@Component({
  selector: 'app-webhook-secret-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatDialogModule, MatButtonModule, MatIconModule, TranslatePipe],
  template: `
    <h2 mat-dialog-title>{{ 'webhooks.secretDialogTitle' | translate }}</h2>
    <mat-dialog-content class="secret-dialog-content">
      <div class="warning-banner">
        <mat-icon>warning_amber</mat-icon>
        <span>{{ 'webhooks.secretWarning' | translate }}</span>
      </div>

      <p class="endpoint-url">{{ data.url }}</p>

      <div class="secret-box">
        <code class="secret-value">{{ data.signingSecret }}</code>
        <button
          mat-stroked-button
          type="button"
          color="primary"
          (click)="copySecret()">
          <mat-icon>{{ copied() ? 'check' : 'content_copy' }}</mat-icon>
          {{ 'webhooks.copySecret' | translate }}
        </button>
      </div>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-flat-button color="primary" type="button" (click)="dialogRef.close()">
        {{ 'common.close' | translate }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .secret-dialog-content {
      display: flex;
      flex-direction: column;
      gap: 16px;
      width: 100%;
      min-width: 0;
      max-width: 100%;
    }
    .warning-banner {
      display: flex;
      align-items: flex-start;
      gap: 10px;
      padding: 12px 14px;
      border-radius: 8px;
      background: #fef3c7;
      color: #92400e;
      font-size: 0.9rem;
      line-height: 1.4;
    }
    .endpoint-url {
      margin: 0;
      font-size: 0.85rem;
      color: var(--text-secondary, #64748b);
      word-break: break-all;
    }
    .secret-box {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      padding: 12px;
      border-radius: 8px;
      border: 1px solid var(--border-color, #e2e8f0);
      background: var(--surface-secondary, #f8fafc);
    }
    .secret-value {
      flex: 1 1 200px;
      min-width: 0;
      font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
      font-size: 0.85rem;
      word-break: break-all;
      user-select: all;
    }
  `]
})
export class WebhookSecretDialogComponent {
  readonly dialogRef = inject(MatDialogRef<WebhookSecretDialogComponent>);
  readonly data = inject<WebhookSecretDialogData>(MAT_DIALOG_DATA);
  private readonly notification = inject(NotificationService);
  private readonly i18n = inject(TranslationService);

  readonly copied = signal(false);

  async copySecret(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.data.signingSecret);
      this.copied.set(true);
      this.notification.success(this.i18n.translate('webhooks.copied'));
    } catch {
      this.notification.error(this.i18n.translate('errors.unknownError'));
    }
  }
}

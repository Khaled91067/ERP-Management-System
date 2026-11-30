import { Component, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTabsModule } from '@angular/material/tabs';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleDatePipe } from '@shared/pipes/localized-formatting.pipes';
import { AuditFieldChange, AuditLog } from '../models/audit-log.model';

@Component({
  selector: 'app-audit-log-detail-dialog',
  imports: [
    MatDialogModule,
    MatButtonModule,
    MatIconModule,
    MatTabsModule,
    TranslatePipe,
    LocaleDatePipe
  ],
  template: `
    <div class="audit-dialog-header">
      <div class="audit-dialog-title">
        <mat-icon>history</mat-icon>
        <div>
          <h2 mat-dialog-title>{{ 'auditLogs.detailTitle' | translate }}</h2>
          <div class="audit-dialog-subtitle">
            <span>{{ data.entityType }}</span>
            <span class="dot">•</span>
            <span dir="ltr">#{{ data.entityId }}</span>
            <span class="dot">•</span>
            <span [class]="'action-badge action-' + data.action.toLowerCase()">
              {{ ('auditLogs.actions.' + data.action) | translate }}
            </span>
          </div>
        </div>
      </div>
      <button mat-icon-button (click)="dialogRef.close()" [attr.aria-label]="'common.close' | translate">
        <mat-icon>close</mat-icon>
      </button>
    </div>

    <mat-dialog-content class="audit-dialog-content">
      <div class="meta-grid">
        <div class="meta-item">
          <span class="meta-label">{{ 'auditLogs.timestamp' | translate }}</span>
          <span class="meta-value">{{ data.occurredAt | localDate:'medium' }}</span>
        </div>
        <div class="meta-item">
          <span class="meta-label">{{ 'auditLogs.actor' | translate }}</span>
          <span class="meta-value" dir="ltr">{{ data.actorName }}</span>
        </div>
        @if (data.actorId) {
          <div class="meta-item">
            <span class="meta-label">{{ 'auditLogs.actorId' | translate }}</span>
            <span class="meta-value mono" dir="ltr">{{ data.actorId }}</span>
          </div>
        }
        <div class="meta-item">
          <span class="meta-label">{{ 'auditLogs.entity' | translate }}</span>
          <span class="meta-value" dir="ltr">{{ data.entityType }} #{{ data.entityId }}</span>
        </div>
      </div>

      <mat-tab-group animationDuration="150ms">
        <mat-tab [label]="'auditLogs.changesTable' | translate">
          <div class="diff-table-wrapper">
            @if (changes().length === 0) {
              <p class="empty-diff">{{ 'auditLogs.noChanges' | translate }}</p>
            } @else {
              <table class="diff-table">
                <thead>
                  <tr>
                    <th>{{ 'auditLogs.field' | translate }}</th>
                    <th>{{ 'auditLogs.oldValue' | translate }}</th>
                    <th>{{ 'auditLogs.newValue' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of changes(); track row.field) {
                    <tr>
                      <td class="field-cell" dir="ltr">{{ row.field }}</td>
                      <td class="value-cell old-cell" dir="ltr">
                        @if (row.hasOld) {
                          <code>{{ row.oldValue }}</code>
                        } @else {
                          <span class="muted">—</span>
                        }
                      </td>
                      <td class="value-cell new-cell" dir="ltr">
                        @if (row.hasNew) {
                          <code>{{ row.newValue }}</code>
                        } @else {
                          <span class="muted">—</span>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            }
          </div>
        </mat-tab>

        <mat-tab [label]="'auditLogs.rawJson' | translate">
          <pre class="raw-json" dir="ltr">{{ formattedJson() }}</pre>
        </mat-tab>
      </mat-tab-group>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-flat-button color="primary" (click)="dialogRef.close()">
        {{ 'common.close' | translate }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .audit-dialog-header {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 12px;
      padding: 20px 24px 12px;
      border-bottom: 1px solid #e2e8f0;
    }

    .audit-dialog-title {
      display: flex;
      align-items: center;
      gap: 12px;

      mat-icon {
        color: #1e40af;
        font-size: 26px;
        width: 26px;
        height: 26px;
      }

      h2 {
        margin: 0;
        padding: 0;
        font-size: 18px;
        font-weight: 600;
        line-height: 1.3;
      }
    }

    .audit-dialog-subtitle {
      display: flex;
      align-items: center;
      flex-wrap: wrap;
      gap: 6px;
      margin-top: 4px;
      font-size: 13px;
      color: #64748b;
    }

    .dot {
      color: #cbd5e1;
    }

    .audit-dialog-content {
      padding: 16px 24px !important;
      max-height: 70vh;
    }

    .meta-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
      gap: 12px;
      padding: 12px 14px;
      margin-bottom: 16px;
      background: #f8fafc;
      border: 1px solid #e2e8f0;
      border-radius: 10px;
    }

    .meta-item {
      display: flex;
      flex-direction: column;
      gap: 2px;
    }

    .meta-label {
      font-size: 11px;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: #64748b;
    }

    .meta-value {
      font-size: 13px;
      font-weight: 500;
      color: #0f172a;
      word-break: break-word;
    }

    .mono {
      font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
    }

    .diff-table-wrapper {
      margin-top: 12px;
      overflow-x: auto;
      border: 1px solid #e2e8f0;
      border-radius: 8px;
    }

    .diff-table {
      width: 100%;
      border-collapse: collapse;
      font-size: 13px;

      th, td {
        padding: 10px 12px;
        text-align: start;
        border-bottom: 1px solid #f1f5f9;
        vertical-align: top;
      }

      th {
        background: #f8fafc;
        font-weight: 600;
        color: #475569;
        font-size: 12px;
      }

      tr:last-child td {
        border-bottom: none;
      }
    }

    .field-cell {
      font-weight: 600;
      color: #1e293b;
      white-space: nowrap;
      font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
      font-size: 12px;
    }

    .value-cell code {
      display: inline-block;
      padding: 2px 6px;
      border-radius: 4px;
      font-size: 12px;
      word-break: break-word;
      white-space: pre-wrap;
    }

    .old-cell code {
      background: #fef2f2;
      color: #991b1b;
    }

    .new-cell code {
      background: #f0fdf4;
      color: #166534;
    }

    .muted {
      color: #94a3b8;
    }

    .empty-diff {
      padding: 24px;
      text-align: center;
      color: #64748b;
      margin: 0;
    }

    .raw-json {
      margin: 12px 0 0;
      padding: 14px;
      background: #0f172a;
      color: #e2e8f0;
      border-radius: 8px;
      font-size: 12px;
      line-height: 1.5;
      overflow-x: auto;
      max-height: 360px;
      font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
    }

    .action-badge {
      display: inline-flex;
      align-items: center;
      padding: 2px 8px;
      border-radius: 999px;
      font-size: 11px;
      font-weight: 600;
    }

    .action-created {
      background: #dcfce7;
      color: #166534;
    }

    .action-updated {
      background: #dbeafe;
      color: #1e40af;
    }

    .action-softdeleted {
      background: #fef3c7;
      color: #92400e;
    }

    .action-deleted {
      background: #fee2e2;
      color: #991b1b;
    }
  `]
})
export class AuditLogDetailDialogComponent {
  readonly dialogRef = inject(MatDialogRef<AuditLogDetailDialogComponent>);
  readonly data = inject<AuditLog>(MAT_DIALOG_DATA);

  readonly changes = signal<AuditFieldChange[]>(this.parseChanges(this.data.changesJson));
  readonly formattedJson = signal<string>(this.formatJson(this.data.changesJson));

  private parseChanges(json: string): AuditFieldChange[] {
    try {
      const parsed = JSON.parse(json) as Record<string, { old?: unknown; new?: unknown }>;
      if (!parsed || typeof parsed !== 'object') {
        return [];
      }

      return Object.entries(parsed).map(([field, diff]) => {
        const hasOld = diff !== null && typeof diff === 'object' && Object.prototype.hasOwnProperty.call(diff, 'old');
        const hasNew = diff !== null && typeof diff === 'object' && Object.prototype.hasOwnProperty.call(diff, 'new');
        return {
          field,
          hasOld,
          hasNew,
          oldValue: hasOld ? this.stringifyValue(diff.old) : '',
          newValue: hasNew ? this.stringifyValue(diff.new) : ''
        };
      });
    } catch {
      return [];
    }
  }

  private stringifyValue(value: unknown): string {
    if (value === null || value === undefined) {
      return 'null';
    }
    if (typeof value === 'object') {
      return JSON.stringify(value);
    }
    return String(value);
  }

  private formatJson(json: string): string {
    try {
      return JSON.stringify(JSON.parse(json), null, 2);
    } catch {
      return json;
    }
  }
}

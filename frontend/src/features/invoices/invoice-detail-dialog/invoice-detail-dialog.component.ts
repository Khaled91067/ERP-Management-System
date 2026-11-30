import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';

import { InvoicesService } from '../invoices.service';
import { Invoice } from '../models/invoice.model';
import { StatusBadgeComponent } from '@shared/components/status-badge/status-badge.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleCurrencyPipe, LocaleDatePipe, LocaleNumberPipe } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-invoice-detail-dialog',
  imports: [
    MatDialogModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTableModule,
    StatusBadgeComponent,
    TranslatePipe,
    LocaleCurrencyPipe,
    LocaleDatePipe,
    LocaleNumberPipe
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="detail-dialog">
      <div class="dialog-header">
        <div class="header-title-group">
          <h2 mat-dialog-title>
            {{ 'invoices.detailsTitle' | translate }} — INV-{{ data.id.toString().padStart(5, '0') }}
          </h2>
          @if (invoice(); as inv) {
            <app-status-badge [status]="inv.status"></app-status-badge>
          }
        </div>
        <button mat-icon-button mat-dialog-close [attr.aria-label]="'common.close' | translate">
          <mat-icon>close</mat-icon>
        </button>
      </div>

      <mat-dialog-content>
        @if (isLoading()) {
          <div class="loading-box">
            <mat-spinner diameter="36"></mat-spinner>
          </div>
        } @else if (hasError()) {
          <div class="error-box">{{ 'common.loadDetailsError' | translate }}</div>
        } @else if (invoice(); as inv) {
          <div class="meta-grid">
            <div class="meta-item">
              <span class="meta-label">{{ 'invoices.customer' | translate }}</span>
              <span class="meta-value">{{ inv.customerName }}</span>
            </div>
            @if (inv.orderId) {
              <div class="meta-item">
                <span class="meta-label">{{ 'invoices.orderRef' | translate }}</span>
                <span class="meta-value">ORD-{{ inv.orderId.toString().padStart(5, '0') }}</span>
              </div>
            }
            <div class="meta-item">
              <span class="meta-label">{{ 'invoices.datePrefix' | translate }}</span>
              <span class="meta-value">{{ inv.invoiceDate | localDate:'mediumDate' }}</span>
            </div>
            <div class="meta-item">
              <span class="meta-label">{{ 'invoices.dueDate' | translate }}</span>
              <span class="meta-value">{{ inv.dueDate | localDate:'mediumDate' }}</span>
            </div>
            @if (inv.paidAt) {
              <div class="meta-item">
                <span class="meta-label">{{ 'invoices.paidAt' | translate }}</span>
                <span class="meta-value">{{ inv.paidAt | localDate:'medium' }}</span>
              </div>
            }
          </div>

          <h3 class="section-title">{{ 'invoices.invoiceLines' | translate }}</h3>

          <div class="table-scroll">
            <table mat-table [dataSource]="inv.lines" class="lines-table">
            <ng-container matColumnDef="description">
              <th mat-header-cell *matHeaderCellDef>{{ 'common.description' | translate }}</th>
              <td mat-cell *matCellDef="let line">{{ line.description }}</td>
            </ng-container>

            <ng-container matColumnDef="qty">
              <th mat-header-cell *matHeaderCellDef class="text-right">{{ 'orders.qty' | translate }}</th>
              <td mat-cell *matCellDef="let line" class="text-right">{{ line.quantity | localNumber }}</td>
            </ng-container>

            <ng-container matColumnDef="unitPrice">
              <th mat-header-cell *matHeaderCellDef class="text-right">{{ 'orders.unitPrice' | translate }}</th>
              <td mat-cell *matCellDef="let line" class="text-right">{{ line.unitPrice | localCurrency }}</td>
            </ng-container>

            <ng-container matColumnDef="taxRate">
              <th mat-header-cell *matHeaderCellDef class="text-right">{{ 'invoices.taxRate' | translate }}</th>
              <td mat-cell *matCellDef="let line" class="text-right">{{ line.taxRate | localNumber }}%</td>
            </ng-container>

            <ng-container matColumnDef="total">
              <th mat-header-cell *matHeaderCellDef class="text-right">{{ 'dashboard.total' | translate }}</th>
              <td mat-cell *matCellDef="let line" class="text-right">{{ line.totalPrice | localCurrency }}</td>
            </ng-container>

            <tr mat-header-row *matHeaderRowDef="lineColumns"></tr>
            <tr mat-row *matRowDef="let row; columns: lineColumns;"></tr>
          </table>
          </div>

          <div class="total-bar">
            <span>{{ 'orders.totalAmountLabel' | translate }}</span>
            <strong>{{ inv.totalAmount | localCurrency }}</strong>
          </div>
        }
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-flat-button color="primary" type="button" mat-dialog-close>{{ 'common.close' | translate }}</button>
      </mat-dialog-actions>
    </div>
  `,
  styles: [`
    .detail-dialog { min-width: min(680px, 88vw); max-width: 100%; }
    .dialog-header { display: flex; align-items: center; justify-content: space-between; padding: 16px 24px 0; gap: 12px; }
    .header-title-group { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; min-width: 0; }
    .dialog-header h2 { margin: 0; padding: 0; font-size: 1.2rem; }
    .loading-box { display: flex; justify-content: center; padding: 36px 0; }
    .error-box { padding: 20px 0; color: #dc2626; text-align: center; }
    .meta-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 170px), 1fr)); gap: 14px; padding: 14px; border-radius: 8px; background: rgba(0, 0, 0, 0.03); margin-bottom: 18px; }
    .meta-item { display: flex; flex-direction: column; gap: 2px; min-width: 0; }
    .meta-label { font-size: 0.78rem; opacity: 0.65; }
    .meta-value { font-weight: 500; overflow-wrap: anywhere; }
    .section-title { margin: 0 0 10px; font-size: 0.95rem; font-weight: 600; }
    .table-scroll { overflow-x: auto; max-width: 100%; }
    .lines-table { width: 100%; }
    .text-right { text-align: end; }
    .total-bar { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 12px; margin-top: 16px; padding-top: 12px; border-top: 1px solid rgba(0, 0, 0, 0.1); font-size: 1.05rem; }
  `]
})
export class InvoiceDetailDialogComponent implements OnInit {
  readonly data = inject<{ id: number }>(MAT_DIALOG_DATA);
  private readonly invoicesService = inject(InvoicesService);

  readonly invoice = signal<Invoice | null>(null);
  readonly isLoading = signal(true);
  readonly hasError = signal(false);
  readonly lineColumns = ['description', 'qty', 'unitPrice', 'taxRate', 'total'];

  ngOnInit(): void {
    this.invoicesService.getInvoice(this.data.id).subscribe({
      next: (res) => {
        this.invoice.set(res);
        this.isLoading.set(false);
      },
      error: () => {
        this.hasError.set(true);
        this.isLoading.set(false);
      }
    });
  }
}

import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';

import { OrdersService } from '../orders.service';
import { Order } from '../models/order.model';
import { StatusBadgeComponent } from '@shared/components/status-badge/status-badge.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleCurrencyPipe, LocaleDatePipe, LocaleNumberPipe } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-order-detail-dialog',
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
            {{ 'orders.detailsTitle' | translate }} — ORD-{{ data.id.toString().padStart(5, '0') }}
          </h2>
          @if (order(); as o) {
            <app-status-badge [status]="o.status"></app-status-badge>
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
        } @else if (order(); as o) {
          <div class="meta-grid">
            <div class="meta-item">
              <span class="meta-label">{{ 'orders.customer' | translate }}</span>
              <span class="meta-value">{{ o.customerName }}</span>
            </div>
            <div class="meta-item">
              <span class="meta-label">{{ 'orders.orderDate' | translate }}</span>
              <span class="meta-value">{{ o.orderDate | localDate:'mediumDate' }}</span>
            </div>
            <div class="meta-item">
              <span class="meta-label">{{ 'orders.paymentMethod' | translate }}</span>
              <span class="meta-value">{{ o.paymentMethod || ('common.na' | translate) }}</span>
            </div>
            <div class="meta-item meta-wide">
              <span class="meta-label">{{ 'orders.shippingAddress' | translate }}</span>
              <span class="meta-value">{{ o.shippingAddress || ('common.na' | translate) }}</span>
            </div>
          </div>

          <h3 class="section-title">{{ 'orders.orderItems' | translate }}</h3>

          <div class="table-scroll">
            <table mat-table [dataSource]="o.lines" class="lines-table">
            <ng-container matColumnDef="product">
              <th mat-header-cell *matHeaderCellDef>{{ 'orders.product' | translate }}</th>
              <td mat-cell *matCellDef="let line">{{ line.productName }}</td>
            </ng-container>

            <ng-container matColumnDef="qty">
              <th mat-header-cell *matHeaderCellDef class="text-right">{{ 'orders.qty' | translate }}</th>
              <td mat-cell *matCellDef="let line" class="text-right">{{ line.quantity | localNumber }}</td>
            </ng-container>

            <ng-container matColumnDef="unitPrice">
              <th mat-header-cell *matHeaderCellDef class="text-right">{{ 'orders.unitPrice' | translate }}</th>
              <td mat-cell *matCellDef="let line" class="text-right">{{ line.unitPrice | localCurrency }}</td>
            </ng-container>

            <ng-container matColumnDef="discount">
              <th mat-header-cell *matHeaderCellDef class="text-right">{{ 'orders.discount' | translate }}</th>
              <td mat-cell *matCellDef="let line" class="text-right">{{ (line.discountPercentage ?? 0) | localNumber }}%</td>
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
            <strong>{{ o.totalAmount | localCurrency }}</strong>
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
    .meta-wide { grid-column: 1 / -1; }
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
export class OrderDetailDialogComponent implements OnInit {
  readonly data = inject<{ id: number }>(MAT_DIALOG_DATA);
  private readonly ordersService = inject(OrdersService);

  readonly order = signal<Order | null>(null);
  readonly isLoading = signal(true);
  readonly hasError = signal(false);
  readonly lineColumns = ['product', 'qty', 'unitPrice', 'discount', 'total'];

  ngOnInit(): void {
    this.ordersService.getOrder(this.data.id).subscribe({
      next: (res) => {
        this.order.set(res);
        this.isLoading.set(false);
      },
      error: () => {
        this.hasError.set(true);
        this.isLoading.set(false);
      }
    });
  }
}

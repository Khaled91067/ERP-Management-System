import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatTabsModule } from '@angular/material/tabs';
import { MatCardModule } from '@angular/material/card';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatNativeDateModule } from '@angular/material/core';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { merge } from 'rxjs';

import { ReportsService } from '../reports.service';
import {
  InventoryReport,
  InvoicesReport,
  ReportType,
  SalesGroupBy,
  SalesReport
} from '../models/report.model';
import { CategoriesService } from '@features/categories/categories.service';
import { Category } from '@features/categories/models/category.model';
import { AuthService } from '@core/auth/auth.service';
import { PERMISSIONS } from '@core/auth/permissions';
import { PageHeaderComponent } from '@shared/components/page-header/page-header.component';
import { StatusBadgeComponent } from '@shared/components/status-badge/status-badge.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleCurrencyPipe, LocaleNumberPipe } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-reports-page',
  imports: [
    ReactiveFormsModule,
    MatTabsModule,
    MatCardModule,
    MatTableModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatDatepickerModule,
    MatNativeDateModule,
    MatSlideToggleModule,
    MatProgressSpinnerModule,
    PageHeaderComponent,
    StatusBadgeComponent,
    TranslatePipe,
    LocaleCurrencyPipe,
    LocaleNumberPipe
  ],
  templateUrl: './reports-page.component.html',
  styleUrl: './reports-page.component.scss'
})
export class ReportsPageComponent implements OnInit {
  private readonly reportsService = inject(ReportsService);
  private readonly categoriesService = inject(CategoriesService);
  private readonly destroyRef = inject(DestroyRef);
  readonly authService = inject(AuthService);
  readonly permissions = PERMISSIONS;

  readonly categories = signal<Category[]>([]);

  // Sales tab state
  readonly salesReport = signal<SalesReport | null>(null);
  readonly salesLoading = signal(false);
  readonly salesFromControl = new FormControl<Date | null>(null);
  readonly salesToControl = new FormControl<Date | null>(null);
  readonly salesGroupByControl = new FormControl<SalesGroupBy>('month', { nonNullable: true });
  readonly maxSeriesRevenue = computed(() => {
    const items = this.salesReport()?.series ?? [];
    return items.reduce((max, item) => Math.max(max, item.revenue), 0) || 1;
  });

  // Inventory tab state
  readonly inventoryReport = signal<InventoryReport | null>(null);
  readonly inventoryLoading = signal(false);
  readonly inventoryCategoryControl = new FormControl<number | null>(null);
  readonly lowStockOnlyControl = new FormControl<boolean>(false, { nonNullable: true });

  // Invoices tab state
  readonly invoicesReport = signal<InvoicesReport | null>(null);
  readonly invoicesLoading = signal(false);
  readonly invoicesFromControl = new FormControl<Date | null>(null);
  readonly invoicesToControl = new FormControl<Date | null>(null);
  readonly invoicesStatusControl = new FormControl<string | null>(null);
  readonly invoiceStatuses = ['Draft', 'Sent', 'Paid', 'Overdue', 'Cancelled'];
  readonly maxAgingAmount = computed(() => {
    const buckets = this.invoicesReport()?.agingBuckets ?? [];
    return buckets.reduce((max, b) => Math.max(max, b.totalAmount), 0) || 1;
  });

  readonly exporting = signal<ReportType | null>(null);

  readonly seriesColumns = ['periodLabel', 'orderCount', 'revenue', 'bar'];
  readonly topProductsColumns = ['productName', 'sku', 'quantitySold', 'revenue'];
  readonly inventoryColumns = ['name', 'categoryName', 'stockQuantity', 'reorderLevel', 'costPrice', 'unitPrice', 'totalCostValue', 'potentialProfit', 'stockStatus'];
  readonly invoiceStatusColumns = ['status', 'count', 'totalAmount'];
  readonly agingColumns = ['bucket', 'count', 'totalAmount', 'bar'];

  ngOnInit(): void {
    if (this.authService.hasPermission(this.permissions.Categories.Read)) {
      this.categoriesService.getCategories({ page: 1, pageSize: 100 }).subscribe({
        next: (res) => this.categories.set(res.items)
      });
    }

    this.loadSalesReport();
    this.loadInventoryReport();
    this.loadInvoicesReport();

    merge(
      this.salesFromControl.valueChanges,
      this.salesToControl.valueChanges,
      this.salesGroupByControl.valueChanges
    ).pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.loadSalesReport());

    merge(
      this.inventoryCategoryControl.valueChanges,
      this.lowStockOnlyControl.valueChanges
    ).pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.loadInventoryReport());

    merge(
      this.invoicesFromControl.valueChanges,
      this.invoicesToControl.valueChanges,
      this.invoicesStatusControl.valueChanges
    ).pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.loadInvoicesReport());
  }

  loadSalesReport(): void {
    this.salesLoading.set(true);
    this.reportsService.getSalesReport({
      from: this.toStartOfDayIso(this.salesFromControl.value),
      to: this.toEndOfDayIso(this.salesToControl.value),
      groupBy: this.salesGroupByControl.value
    }).subscribe({
      next: (res) => {
        this.salesReport.set(res);
        this.salesLoading.set(false);
      },
      error: () => this.salesLoading.set(false)
    });
  }

  loadInventoryReport(): void {
    this.inventoryLoading.set(true);
    this.reportsService.getInventoryReport({
      categoryId: this.inventoryCategoryControl.value,
      lowStockOnly: this.lowStockOnlyControl.value
    }).subscribe({
      next: (res) => {
        this.inventoryReport.set(res);
        this.inventoryLoading.set(false);
      },
      error: () => this.inventoryLoading.set(false)
    });
  }

  loadInvoicesReport(): void {
    this.invoicesLoading.set(true);
    this.reportsService.getInvoicesReport({
      from: this.toStartOfDayIso(this.invoicesFromControl.value),
      to: this.toEndOfDayIso(this.invoicesToControl.value),
      status: this.invoicesStatusControl.value
    }).subscribe({
      next: (res) => {
        this.invoicesReport.set(res);
        this.invoicesLoading.set(false);
      },
      error: () => this.invoicesLoading.set(false)
    });
  }

  exportCsv(type: ReportType): void {
    this.exporting.set(type);
    const params =
      type === 'sales'
        ? {
            from: this.toStartOfDayIso(this.salesFromControl.value),
            to: this.toEndOfDayIso(this.salesToControl.value),
            groupBy: this.salesGroupByControl.value
          }
        : type === 'inventory'
          ? {
              categoryId: this.inventoryCategoryControl.value,
              lowStockOnly: this.lowStockOnlyControl.value
            }
          : {
              from: this.toStartOfDayIso(this.invoicesFromControl.value),
              to: this.toEndOfDayIso(this.invoicesToControl.value),
              status: this.invoicesStatusControl.value
            };

    this.reportsService.exportCsv(type, params).subscribe({
      next: (blob) => {
        const dateStamp = new Date().toISOString().slice(0, 10).replace(/-/g, '');
        const url = window.URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = url;
        anchor.download = `erp-${type}-report-${dateStamp}.csv`;
        anchor.click();
        window.URL.revokeObjectURL(url);
        this.exporting.set(null);
      },
      error: () => this.exporting.set(null)
    });
  }

  getBarPercent(value: number, max: number): number {
    if (max <= 0 || value <= 0) return 0;
    return Math.min(100, Math.round((value / max) * 100));
  }

  getStockStatusClass(status: string): string {
    return `stock-pill stock-${status.toLowerCase()}`;
  }

  getAgingClass(bucket: string): string {
    if (bucket === 'Current') return 'bar-fill aging-current';
    if (bucket.startsWith('1-30')) return 'bar-fill aging-warn';
    if (bucket.startsWith('31-60')) return 'bar-fill aging-orange';
    return 'bar-fill aging-critical';
  }

  private toStartOfDayIso(date: Date | null): string | undefined {
    if (!date) return undefined;
    return new Date(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate(), 0, 0, 0, 0)).toISOString();
  }

  private toEndOfDayIso(date: Date | null): string | undefined {
    if (!date) return undefined;
    return new Date(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate(), 23, 59, 59, 999)).toISOString();
  }
}

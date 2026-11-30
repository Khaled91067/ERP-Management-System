import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { DashboardService } from './dashboard.service';
import { DashboardSummary } from './models/dashboard.model';
import { AuthService } from '@core/auth/auth.service';
import { PERMISSIONS } from '@core/auth/permissions';
import { StatusBadgeComponent } from '@shared/components/status-badge/status-badge.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleCurrencyPipe, LocaleDatePipe, LocaleNumberPipe } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-dashboard',
  imports: [
    RouterLink,
    MatCardModule,
    MatIconModule,
    MatButtonModule,
    MatTableModule,
    MatTooltipModule,
    MatProgressSpinnerModule,
    StatusBadgeComponent,
    TranslatePipe,
    LocaleCurrencyPipe,
    LocaleDatePipe,
    LocaleNumberPipe
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit {
  private readonly dashboardService = inject(DashboardService);
  readonly authService = inject(AuthService);
  readonly permissions = PERMISSIONS;

  readonly data = signal<DashboardSummary | null>(null);
  readonly isLoading = signal(true);
  readonly hasError = signal(false);

  readonly hasAnyMetrics = computed(() => {
    const d = this.data();
    return !!(d && (d.sales || d.inventory || d.finance || d.purchasing));
  });

  readonly recentOrdersColumns = ['id', 'customerName', 'orderDate', 'status', 'totalAmount'];
  readonly lowStockColumns = ['name', 'stock', 'reorderLevel'];

  ngOnInit(): void {
    this.loadData();
  }

  loadData(): void {
    this.isLoading.set(true);
    this.hasError.set(false);

    this.dashboardService.getDashboardSummary().subscribe({
      next: (result) => {
        this.data.set(result);
        this.isLoading.set(false);
      },
      error: () => {
        this.hasError.set(true);
        this.isLoading.set(false);
      }
    });
  }
}

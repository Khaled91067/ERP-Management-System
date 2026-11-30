import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatTableModule } from '@angular/material/table';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatNativeDateModule } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { MatTooltipModule } from '@angular/material/tooltip';
import { debounceTime, distinctUntilChanged, merge } from 'rxjs';

import { AuditLogsService } from '../audit-logs.service';
import { AuditAction, AuditLog } from '../models/audit-log.model';
import { AuditLogDetailDialogComponent } from '../audit-log-detail-dialog/audit-log-detail-dialog.component';
import { PageHeaderComponent } from '@shared/components/page-header/page-header.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleDatePipe } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-audit-logs-list',
  imports: [
    ReactiveFormsModule,
    MatTableModule,
    MatPaginatorModule,
    MatButtonModule,
    MatIconModule,
    MatInputModule,
    MatFormFieldModule,
    MatSelectModule,
    MatDatepickerModule,
    MatNativeDateModule,
    MatTooltipModule,
    PageHeaderComponent,
    TranslatePipe,
    LocaleDatePipe
  ],
  templateUrl: './audit-logs-list.component.html',
  styleUrl: './audit-logs-list.component.scss'
})
export class AuditLogsListComponent implements OnInit {
  private readonly auditLogsService = inject(AuditLogsService);
  private readonly dialog = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);

  readonly columns = ['occurredAt', 'actorName', 'action', 'entityType', 'entityId', 'actions'];

  readonly entityTypes = [
    'Product',
    'Category',
    'Customer',
    'Supplier',
    'Order',
    'Invoice',
    'PurchaseOrder',
    'Employee',
    'Department',
    'User',
    'Role'
  ];

  readonly actions: AuditAction[] = ['Created', 'Updated', 'SoftDeleted', 'Deleted'];

  readonly logs = signal<AuditLog[]>([]);
  readonly totalItems = signal(0);
  readonly pageSize = signal(20);
  readonly pageIndex = signal(0);
  readonly isLoading = signal(false);

  readonly entityTypeControl = new FormControl<string | null>(null);
  readonly actionControl = new FormControl<string | null>(null);
  readonly actorControl = new FormControl('');
  readonly entityIdControl = new FormControl('');
  readonly fromDateControl = new FormControl<Date | null>(null);
  readonly toDateControl = new FormControl<Date | null>(null);

  ngOnInit(): void {
    this.loadLogs();

    merge(
      this.actorControl.valueChanges.pipe(debounceTime(300), distinctUntilChanged()),
      this.entityIdControl.valueChanges.pipe(debounceTime(300), distinctUntilChanged()),
      this.entityTypeControl.valueChanges,
      this.actionControl.valueChanges,
      this.fromDateControl.valueChanges,
      this.toDateControl.valueChanges
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.pageIndex.set(0);
        this.loadLogs();
      });
  }

  loadLogs(): void {
    this.isLoading.set(true);

    const fromDate = this.fromDateControl.value;
    const toDate = this.toDateControl.value;

    const fromIso = fromDate
      ? new Date(Date.UTC(fromDate.getFullYear(), fromDate.getMonth(), fromDate.getDate(), 0, 0, 0, 0)).toISOString()
      : undefined;

    const toIso = toDate
      ? new Date(Date.UTC(toDate.getFullYear(), toDate.getMonth(), toDate.getDate(), 23, 59, 59, 999)).toISOString()
      : undefined;

    this.auditLogsService.getAuditLogs({
      page: this.pageIndex() + 1,
      pageSize: this.pageSize(),
      entityType: this.entityTypeControl.value || undefined,
      action: this.actionControl.value || undefined,
      actor: this.actorControl.value?.trim() || undefined,
      entityId: this.entityIdControl.value?.trim() || undefined,
      from: fromIso,
      to: toIso
    }).subscribe({
      next: (result) => {
        this.logs.set(result.items);
        this.totalItems.set(result.total);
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
    this.loadLogs();
  }

  clearFilters(): void {
    this.entityTypeControl.setValue(null, { emitEvent: false });
    this.actionControl.setValue(null, { emitEvent: false });
    this.actorControl.setValue('', { emitEvent: false });
    this.entityIdControl.setValue('', { emitEvent: false });
    this.fromDateControl.setValue(null, { emitEvent: false });
    this.toDateControl.setValue(null, { emitEvent: false });
    this.pageIndex.set(0);
    this.loadLogs();
  }

  hasActiveFilters(): boolean {
    return !!(
      this.entityTypeControl.value ||
      this.actionControl.value ||
      this.actorControl.value?.trim() ||
      this.entityIdControl.value?.trim() ||
      this.fromDateControl.value ||
      this.toDateControl.value
    );
  }

  openDetails(log: AuditLog): void {
    this.dialog.open(AuditLogDetailDialogComponent, {
      data: log,
      width: 'min(760px, 94vw)',
      maxWidth: '94vw',
      panelClass: 'audit-log-detail-panel'
    });
  }

  getActionClass(action: string): string {
    return `action-badge action-${action.toLowerCase()}`;
  }
}

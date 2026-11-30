import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { AbstractControl, FormControl, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatIconModule } from '@angular/material/icon';
import { toSignal } from '@angular/core/rxjs-interop';

import { Product } from '../models/product.model';
import { ProductsService } from '../products.service';
import { NotificationService } from '@core/services/notification.service';
import { TranslationService } from '@core/i18n/translation.service';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleNumberPipe } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-adjust-stock-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatIconModule,
    TranslatePipe,
    LocaleNumberPipe
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="adjust-stock-dialog">
      <div class="dialog-header">
        <mat-icon class="header-icon">inventory</mat-icon>
        <h2 mat-dialog-title>{{ 'products.adjustStockTitle' | translate }}</h2>
      </div>

      <mat-dialog-content>
        <div class="product-summary">
          <div class="product-title">{{ product.name }}</div>
          <div class="product-sku">{{ 'products.skuLabel' | translate }}: {{ product.sku }}</div>
        </div>

        <div class="stock-metrics">
          <div class="metric">
            <span class="metric-label">{{ 'products.currentStock' | translate }}</span>
            <span class="metric-value">{{ product.stockQuantity | localNumber }}</span>
          </div>
          <div class="metric">
            <span class="metric-label">{{ 'products.resultingStock' | translate }}</span>
            <span
              class="metric-value"
              [class.metric-danger]="resultingStock() < 0"
              [class.metric-warning]="resultingStock() >= 0 && resultingStock() <= product.reorderLevel"
            >
              {{ resultingStock() | localNumber }}
            </span>
          </div>
        </div>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>{{ 'products.quantityChange' | translate }}</mat-label>
          <input
            matInput
            type="number"
            step="1"
            [formControl]="quantityChangeControl"
            [placeholder]="'products.quantityChangePlaceholder' | translate"
          />
          <mat-hint>{{ 'products.quantityChangeHint' | translate }}</mat-hint>
          @if (quantityChangeControl.hasError('required')) {
            <mat-error>{{ 'validation.required' | translate }}</mat-error>
          } @else if (quantityChangeControl.hasError('nonZero')) {
            <mat-error>{{ 'products.quantityChangeNonZero' | translate }}</mat-error>
          } @else if (quantityChangeControl.hasError('integer')) {
            <mat-error>{{ 'products.quantityChangeInteger' | translate }}</mat-error>
          } @else if (quantityChangeControl.hasError('insufficientStock')) {
            <mat-error>{{ 'products.resultingStockNegative' | translate }}</mat-error>
          }
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" [mat-dialog-close]="false" [disabled]="isSubmitting()">
          {{ 'common.cancel' | translate }}
        </button>
        <button
          mat-flat-button
          color="primary"
          type="button"
          (click)="submit()"
          [disabled]="quantityChangeControl.invalid || isSubmitting()"
        >
          {{ isSubmitting() ? ('common.saving' | translate) : ('products.applyAdjustment' | translate) }}
        </button>
      </mat-dialog-actions>
    </div>
  `,
  styles: [`
    .adjust-stock-dialog {
      width: min(400px, calc(100vw - 32px));
      max-width: 100%;
    }
    .dialog-header {
      display: flex;
      align-items: center;
      gap: 10px;
      padding: 20px 24px 0;
    }
    .dialog-header h2 {
      margin: 0;
      padding: 0;
    }
    .header-icon {
      color: var(--color-primary, #c66a45);
    }
    .product-summary {
      margin-bottom: 16px;
    }
    .product-title {
      font-weight: 600;
      font-size: 1rem;
    }
    .product-sku {
      font-size: 0.85rem;
      opacity: 0.7;
    }
    .stock-metrics {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 12px;
      margin-bottom: 18px;
      padding: 12px;
      border-radius: 8px;
      background: rgba(0, 0, 0, 0.03);
    }
    .metric {
      display: flex;
      flex-direction: column;
      gap: 4px;
      min-width: 0;
    }
    .metric-label {
      font-size: 0.78rem;
      opacity: 0.7;
    }
    .metric-value {
      font-size: 1.25rem;
      font-weight: 600;
    }
    .metric-warning {
      color: #b45309;
    }
    .metric-danger {
      color: #dc2626;
    }
    .full-width {
      width: 100%;
    }
  `]
})
export class AdjustStockDialogComponent {
  readonly product = inject<Product>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<AdjustStockDialogComponent>);
  private readonly productsService = inject(ProductsService);
  private readonly notification = inject(NotificationService);
  private readonly i18n = inject(TranslationService);

  readonly isSubmitting = signal(false);

  readonly quantityChangeControl = new FormControl<number | null>(null, [
    Validators.required,
    this.validateDelta.bind(this)
  ]);

  private readonly deltaValue = toSignal(this.quantityChangeControl.valueChanges, { initialValue: null });

  readonly resultingStock = computed(() => {
    const raw = this.deltaValue();
    const delta = raw !== null && Number.isFinite(Number(raw)) ? Number(raw) : 0;
    return this.product.stockQuantity + delta;
  });

  private validateDelta(control: AbstractControl): ValidationErrors | null {
    const raw = control.value;
    if (raw === null || raw === undefined || raw === '') {
      return null;
    }
    const num = Number(raw);
    if (!Number.isInteger(num)) {
      return { integer: true };
    }
    if (num === 0) {
      return { nonZero: true };
    }
    if (this.product.stockQuantity + num < 0) {
      return { insufficientStock: true };
    }
    return null;
  }

  submit(): void {
    if (this.quantityChangeControl.invalid || this.isSubmitting()) {
      this.quantityChangeControl.markAsTouched();
      return;
    }

    const delta = Number(this.quantityChangeControl.value);
    this.isSubmitting.set(true);

    this.productsService.adjustStock(this.product.id, delta).subscribe({
      next: () => {
        this.notification.success(this.i18n.translate('products.stockAdjustedSuccess'));
        this.dialogRef.close(true);
      },
      error: () => {
        this.isSubmitting.set(false);
      }
    });
  }
}

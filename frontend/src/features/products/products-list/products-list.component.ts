import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink, Router } from '@angular/router';
import { MatTableModule } from '@angular/material/table';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatDialog } from '@angular/material/dialog';
import { MatTooltipModule } from '@angular/material/tooltip';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { ProductsService } from '../products.service';
import { Product } from '../models/product.model';
import { AdjustStockDialogComponent } from '../adjust-stock-dialog/adjust-stock-dialog.component';
import { CategoriesService } from '@features/categories/categories.service';
import { Category } from '@features/categories/models/category.model';
import { AuthService } from '@core/auth/auth.service';
import { PERMISSIONS } from '@core/auth/permissions';
import { TranslationService } from '@core/i18n/translation.service';
import { NotificationService } from '@core/services/notification.service';
import { ConfirmationDialogComponent } from '@shared/components/confirmation-dialog/confirmation-dialog.component';
import { PageHeaderComponent } from '@shared/components/page-header/page-header.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleCurrencyPipe, LocaleNumberPipe } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-products-list',
  imports: [
    RouterLink,
    ReactiveFormsModule,
    MatTableModule,
    MatPaginatorModule,
    MatButtonModule,
    MatIconModule,
    MatInputModule,
    MatFormFieldModule,
    MatSelectModule,
    MatTooltipModule,
    PageHeaderComponent,
    TranslatePipe,
    LocaleCurrencyPipe,
    LocaleNumberPipe
  ],
  templateUrl: './products-list.component.html',
  styleUrl: './products-list.component.scss'
})
export class ProductsListComponent implements OnInit {
  private readonly productsService = inject(ProductsService);
  private readonly categoriesService = inject(CategoriesService);
  private readonly notification = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(TranslationService);
  private readonly destroyRef = inject(DestroyRef);
  readonly authService = inject(AuthService);
  readonly permissions = PERMISSIONS;
  readonly router = inject(Router);

  readonly columns = ['name', 'category', 'price', 'stock', 'actions'];
  readonly products = signal<Product[]>([]);
  readonly categories = signal<Category[]>([]);
  readonly totalItems = signal(0);
  readonly pageSize = signal(20);
  readonly pageIndex = signal(0);
  readonly isLoading = signal(false);

  readonly searchControl = new FormControl('');
  readonly categoryControl = new FormControl<number | null>(null);

  ngOnInit(): void {
    if (this.authService.hasPermission(this.permissions.Categories.Read)) {
      this.loadCategories();
    }
    this.loadProducts();

    this.searchControl.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.pageIndex.set(0);
        this.loadProducts();
      });

    this.categoryControl.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.pageIndex.set(0);
        this.loadProducts();
      });
  }

  loadCategories(): void {
    this.categoriesService.getCategories({ page: 1, pageSize: 100 }).subscribe({
      next: (res) => this.categories.set(res.items)
    });
  }

  loadProducts(): void {
    this.isLoading.set(true);
    const categoryId = this.categoryControl.value;

    this.productsService.getProducts({
      page: this.pageIndex() + 1,
      pageSize: this.pageSize(),
      search: this.searchControl.value || undefined,
      categoryId: categoryId !== null ? categoryId : undefined
    }).subscribe({
      next: (result) => {
        this.products.set(result.items);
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
    this.loadProducts();
  }

  isLowStock(product: Product): boolean {
    return product.stockQuantity <= product.reorderLevel;
  }

  openAdjustStock(product: Product): void {
    const dialogRef = this.dialog.open(AdjustStockDialogComponent, {
      data: product,
      width: '440px',
      maxWidth: '95vw'
    });

    dialogRef.afterClosed().subscribe(adjusted => {
      if (adjusted) {
        this.loadProducts();
      }
    });
  }

  deleteProduct(product: Product): void {
    const dialogRef = this.dialog.open(ConfirmationDialogComponent, {
      data: {
        title: this.i18n.translate('products.deleteTitle'),
        message: this.i18n.translate('products.deleteMessage', { name: product.name }),
        danger: true
      }
    });

    dialogRef.afterClosed().subscribe(confirmed => {
      if (confirmed) {
        this.productsService.deleteProduct(product.id).subscribe({
          next: () => {
            this.notification.success(this.i18n.translate('products.deletedSuccess'));
            this.loadProducts();
          }
        });
      }
    });
  }
}

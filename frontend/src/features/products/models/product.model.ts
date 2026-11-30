import { PaginationParams } from '@core/models/pagination.model';

export interface Product {
  id: number;
  name: string;
  sku: string;
  unitPrice: number;
  costPrice: number;
  stockQuantity: number;
  initialStockQuantity?: number;
  reorderLevel: number;
  categoryId: number;
  categoryName: string;
  rowVersion?: string | null;
}

export interface ProductPaginationParams extends PaginationParams {
  categoryId?: number;
}

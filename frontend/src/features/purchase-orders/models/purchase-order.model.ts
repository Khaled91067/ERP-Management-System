import { PaginationParams } from '@core/models/pagination.model';

export interface PurchaseOrderLine {
  id: number;
  productId: number;
  productName: string;
  quantity: number;
  unitCost: number;
  totalCost: number;
}

export interface PurchaseOrder {
  id: number;
  supplierId: number;
  supplierName: string;
  orderDate: string;
  expectedDelivery: string;
  status: string;
  totalAmount: number;
  approvedByUserId?: number | null;
  receivedByUserId?: number | null;
  createdBy?: string | null;
  lines?: PurchaseOrderLine[];
  rowVersion?: string | null;
}

export interface CreatePurchaseOrderLineRequest {
  productId: number;
  quantity: number;
  unitCost: number;
}

export interface CreatePurchaseOrderRequest {
  supplierId: number;
  expectedDelivery: string;
  lines: CreatePurchaseOrderLineRequest[];
}

export interface PurchaseOrderPaginationParams extends PaginationParams {
  supplierId?: number;
  status?: string;
}

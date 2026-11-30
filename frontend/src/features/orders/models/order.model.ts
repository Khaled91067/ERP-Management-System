import { PaginationParams } from '@core/models/pagination.model';

export interface OrderLine {
  id: number;
  productId: number;
  productName: string;
  quantity: number;
  unitPrice: number;
  discountPercentage?: number;
  totalPrice: number;
}

export interface Order {
  id: number;
  customerId: number;
  customerName: string;
  orderDate: string;
  status: string;
  paymentMethod?: string;
  shippingAddress?: string;
  totalAmount: number;
  lines: OrderLine[];
  rowVersion?: string | null;
}

export interface CreateOrderLineRequest {
  productId: number;
  quantity: number;
  unitPrice: number;
  discountPercentage: number;
}

export interface CreateOrderRequest {
  customerId: number;
  paymentMethod: string;
  shippingAddress: string;
  lines: CreateOrderLineRequest[];
}

export interface OrderPaginationParams extends PaginationParams {
  customerId?: number;
  status?: string;
}

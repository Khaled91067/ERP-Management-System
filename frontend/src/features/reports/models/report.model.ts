export type SalesGroupBy = 'day' | 'week' | 'month';
export type ReportType = 'sales' | 'inventory' | 'invoices';

export interface SalesTimeSeriesItem {
  periodLabel: string;
  orderCount: number;
  revenue: number;
}

export interface TopSellingProduct {
  productId: number;
  productName: string;
  sku: string;
  quantitySold: number;
  revenue: number;
}

export interface SalesReport {
  totalRevenue: number;
  totalOrders: number;
  averageOrderValue: number;
  groupBy: SalesGroupBy | string;
  series: SalesTimeSeriesItem[];
  topProducts: TopSellingProduct[];
}

export interface InventoryReportItem {
  id: number;
  sku: string;
  name: string;
  categoryName: string;
  stockQuantity: number;
  reorderLevel: number;
  costPrice: number;
  unitPrice: number;
  totalCostValue: number;
  potentialProfit: number;
  stockStatus: 'Healthy' | 'LowStock' | 'OutOfStock' | string;
}

export interface InventoryReport {
  totalSkus: number;
  totalUnitsInStock: number;
  totalCostValue: number;
  totalRetailValue: number;
  lowStockCount: number;
  outOfStockCount: number;
  items: InventoryReportItem[];
}

export interface InvoiceStatusSummary {
  status: string;
  count: number;
  totalAmount: number;
}

export interface AgingBucket {
  bucket: string;
  count: number;
  totalAmount: number;
}

export interface InvoicesReport {
  totalInvoiceCount: number;
  totalInvoicedAmount: number;
  totalPaidAmount: number;
  totalUnpaidAmount: number;
  byStatus: InvoiceStatusSummary[];
  agingBuckets: AgingBucket[];
}

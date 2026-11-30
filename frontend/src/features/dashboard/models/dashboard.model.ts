export interface DashboardRecentOrder {
  id: number;
  customerName: string;
  orderDate: string;
  status: string;
  totalAmount: number;
}

export interface SalesMetrics {
  totalRevenue: number;
  totalOrders: number;
  pendingOrders: number;
  revenueThisMonth: number;
  revenueLastMonth: number;
  recentOrders: DashboardRecentOrder[];
}

export interface LowStockProductSummary {
  id: number;
  name: string;
  sku: string;
  stockQuantity: number;
  reorderLevel: number;
}

export interface InventoryMetrics {
  totalActiveProducts: number;
  lowStockCount: number;
  outOfStockCount: number;
  totalInventoryCostValue: number;
  lowStockProducts: LowStockProductSummary[];
}

export interface FinanceMetrics {
  openReceivables: number;
  overdueInvoicesCount: number;
  overdueInvoicesAmount: number;
  collectedRevenue: number;
}

export interface PurchasingMetrics {
  awaitingApprovalCount: number;
  awaitingReceiptCount: number;
}

export interface DashboardSummary {
  sales: SalesMetrics | null;
  inventory: InventoryMetrics | null;
  finance: FinanceMetrics | null;
  purchasing: PurchasingMetrics | null;
}

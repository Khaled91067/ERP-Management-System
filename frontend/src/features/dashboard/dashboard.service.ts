import { Injectable, inject } from '@angular/core';
import { ApiService } from '@core/services/api.service';
import { AuthService } from '@core/auth/auth.service';
import { PERMISSIONS } from '@core/auth/permissions';
import { PaginatedResult } from '@core/models/api-response.model';
import { Customer } from '@features/customers/models/customer.model';
import { Order } from '@features/orders/models/order.model';
import { Product } from '@features/products/models/product.model';
import { Observable, forkJoin, map, of } from 'rxjs';
import { DashboardData, LowStockAlert, RecentOrder } from './models/dashboard.model';

@Injectable({
  providedIn: 'root'
})
export class DashboardService {
  private readonly apiService = inject(ApiService);
  private readonly authService = inject(AuthService);

  getDashboardData(): Observable<DashboardData> {
    const emptyPage = <T>(): PaginatedResult<T> => ({
      items: [],
      total: 0,
      page: 1,
      pageSize: 1,
      totalPages: 0
    });

    const orders$ = this.authService.hasPermission(PERMISSIONS.Orders.Read)
      ? this.apiService.getAll<Order>('orders', { page: 1, pageSize: 100 })
      : of(emptyPage<Order>());

    const products$ = this.authService.hasPermission(PERMISSIONS.Products.Read)
      ? this.apiService.getAll<Product>('products', { page: 1, pageSize: 100 })
      : of(emptyPage<Product>());

    const customers$ = this.authService.hasPermission(PERMISSIONS.Customers.Read)
      ? this.apiService.getAll<Customer>('customers', { page: 1, pageSize: 1 })
      : of(emptyPage<Customer>());

    return forkJoin([orders$, products$, customers$]).pipe(
      map(([orders, products, customers]) => {
        const orderItems = orders.items;
        const productItems = products.items;

        // Calculate metrics (exclude cancelled orders from revenue)
        const totalRevenue = orderItems
          .filter(order => order.status?.toLowerCase() !== 'cancelled')
          .reduce((sum, order) => sum + (order.totalAmount || 0), 0);

        // Find low stock products
        const lowStockProducts: LowStockAlert[] = productItems
          .filter(p => (p.stockQuantity ?? 0) <= (p.reorderLevel ?? 0))
          .slice(0, 5)
          .map(p => ({
            id: p.id,
            name: p.name || 'Unnamed Product',
            sku: p.sku || 'N/A',
            stockQuantity: p.stockQuantity ?? 0,
            reorderLevel: p.reorderLevel ?? 0
          }));

        // Get recent orders
        const recentOrders: RecentOrder[] = [...orderItems]
          .sort((a, b) => new Date(b.orderDate).getTime() - new Date(a.orderDate).getTime())
          .slice(0, 5)
          .map(o => ({
            id: o.id,
            orderDate: o.orderDate,
            customerName: o.customerName || `Customer #${o.customerId}`,
            status: o.status || 'PENDING',
            totalAmount: o.totalAmount || 0
          }));

        return {
          metrics: {
            totalRevenue,
            totalOrders: orders.total ?? orderItems.length,
            totalProducts: products.total ?? productItems.length,
            totalCustomers: customers.total ?? 0
          },
          recentOrders,
          lowStockProducts
        };
      })
    );
  }
}

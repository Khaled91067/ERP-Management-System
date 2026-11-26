import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const PURCHASE_ORDERS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./purchase-orders-list/purchase-orders-list.component').then(m => m.PurchaseOrdersListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.PurchaseOrders.Write)],
    loadComponent: () => import('./purchase-order-form/purchase-order-form.component').then(m => m.PurchaseOrderFormComponent)
  }
];

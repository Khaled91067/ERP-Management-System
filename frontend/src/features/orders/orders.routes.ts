import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const ORDERS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./orders-list/orders-list.component').then(m => m.OrdersListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Orders.Write)],
    loadComponent: () => import('./order-form/order-form.component').then(m => m.OrderFormComponent)
  }
];

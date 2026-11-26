import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const CUSTOMERS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./customers-list/customers-list.component').then(m => m.CustomersListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Customers.Write)],
    loadComponent: () => import('./customer-form/customer-form.component').then(m => m.CustomerFormComponent)
  },
  {
    path: ':id/edit',
    canActivate: [permissionGuard(PERMISSIONS.Customers.Write)],
    loadComponent: () => import('./customer-form/customer-form.component').then(m => m.CustomerFormComponent)
  }
];

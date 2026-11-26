import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const SUPPLIERS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./suppliers-list/suppliers-list.component').then(m => m.SuppliersListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Suppliers.Write)],
    loadComponent: () => import('./supplier-form/supplier-form.component').then(m => m.SupplierFormComponent)
  },
  {
    path: ':id/edit',
    canActivate: [permissionGuard(PERMISSIONS.Suppliers.Write)],
    loadComponent: () => import('./supplier-form/supplier-form.component').then(m => m.SupplierFormComponent)
  }
];

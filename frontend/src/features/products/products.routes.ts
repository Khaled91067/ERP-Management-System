import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const PRODUCTS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./products-list/products-list.component').then(m => m.ProductsListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Products.Write)],
    loadComponent: () => import('./product-form/product-form.component').then(m => m.ProductFormComponent)
  },
  {
    path: ':id/edit',
    canActivate: [permissionGuard(PERMISSIONS.Products.Write)],
    loadComponent: () => import('./product-form/product-form.component').then(m => m.ProductFormComponent)
  }
];

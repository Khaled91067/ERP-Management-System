import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const CATEGORIES_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./categories-list/categories-list.component').then(m => m.CategoriesListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Categories.Write)],
    loadComponent: () => import('./category-form/category-form.component').then(m => m.CategoryFormComponent)
  },
  {
    path: ':id/edit',
    canActivate: [permissionGuard(PERMISSIONS.Categories.Write)],
    loadComponent: () => import('./category-form/category-form.component').then(m => m.CategoryFormComponent)
  }
];

import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const DEPARTMENTS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./departments-list/departments-list.component').then(m => m.DepartmentsListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Departments.Write)],
    loadComponent: () => import('./department-form/department-form.component').then(m => m.DepartmentFormComponent)
  }
];

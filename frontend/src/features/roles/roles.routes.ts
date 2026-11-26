import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const ROLES_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./roles-list/roles-list.component').then(m => m.RolesListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Roles.Write)],
    loadComponent: () => import('./role-form/role-form.component').then(m => m.RoleFormComponent)
  },
  {
    path: ':id/edit',
    canActivate: [permissionGuard(PERMISSIONS.Roles.Write)],
    loadComponent: () => import('./role-form/role-form.component').then(m => m.RoleFormComponent)
  }
];

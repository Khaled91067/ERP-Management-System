import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const USERS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./users-list/users-list.component').then(m => m.UsersListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Users.Write)],
    loadComponent: () => import('./user-form/user-form.component').then(m => m.UserFormComponent)
  },
  {
    path: ':id/edit',
    canActivate: [permissionGuard(PERMISSIONS.Users.Write)],
    loadComponent: () => import('./user-form/user-form.component').then(m => m.UserFormComponent)
  }
];

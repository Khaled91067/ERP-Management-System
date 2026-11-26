import { Routes } from '@angular/router';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const INVOICES_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./invoices-list/invoices-list.component').then(m => m.InvoicesListComponent)
  },
  {
    path: 'new',
    canActivate: [permissionGuard(PERMISSIONS.Invoices.Write)],
    loadComponent: () => import('./invoice-form/invoice-form.component').then(m => m.InvoiceFormComponent)
  }
];

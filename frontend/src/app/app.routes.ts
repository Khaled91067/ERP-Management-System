import { Routes } from '@angular/router';
import { authGuard } from '@core/guards/auth.guard';
import { permissionGuard } from '@core/guards/permission.guard';
import { PERMISSIONS } from '@core/auth/permissions';

export const routes: Routes = [
  {
    path: '',
    redirectTo: 'admin',
    pathMatch: 'full'
  },
  {
    path: 'admin',
    loadComponent: () => import('@layout/admin-layout/admin-layout.component').then(m => m.AdminLayoutComponent),
    canActivate: [authGuard],
    children: [
      {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full'
      },
      // Overview
      {
        path: 'dashboard',
        loadComponent: () => import('@features/dashboard/dashboard.component').then(m => m.DashboardComponent)
      },
      {
        path: 'reports',
        canActivate: [permissionGuard(PERMISSIONS.Reports.Read)],
        loadChildren: () => import('@features/reports/reports.routes').then(m => m.REPORTS_ROUTES)
      },
      // Sales
      {
        path: 'orders',
        canActivate: [permissionGuard(PERMISSIONS.Orders.Read)],
        loadChildren: () => import('@features/orders/orders.routes').then(m => m.ORDERS_ROUTES)
      },
      {
        path: 'customers',
        canActivate: [permissionGuard(PERMISSIONS.Customers.Read)],
        loadChildren: () => import('@features/customers/customers.routes').then(m => m.CUSTOMERS_ROUTES)
      },
      // Inventory
      {
        path: 'products',
        canActivate: [permissionGuard(PERMISSIONS.Products.Read)],
        loadChildren: () => import('@features/products/products.routes').then(m => m.PRODUCTS_ROUTES)
      },
      {
        path: 'categories',
        canActivate: [permissionGuard(PERMISSIONS.Categories.Read)],
        loadChildren: () => import('@features/categories/categories.routes').then(m => m.CATEGORIES_ROUTES)
      },
      // Purchasing
      {
        path: 'suppliers',
        canActivate: [permissionGuard(PERMISSIONS.Suppliers.Read)],
        loadChildren: () => import('@features/suppliers/suppliers.routes').then(m => m.SUPPLIERS_ROUTES)
      },
      {
        path: 'purchase-orders',
        canActivate: [permissionGuard(PERMISSIONS.PurchaseOrders.Read)],
        loadChildren: () => import('@features/purchase-orders/purchase-orders.routes').then(m => m.PURCHASE_ORDERS_ROUTES)
      },
      // Finance
      {
        path: 'invoices',
        canActivate: [permissionGuard(PERMISSIONS.Invoices.Read)],
        loadChildren: () => import('@features/invoices/invoices.routes').then(m => m.INVOICES_ROUTES)
      },
      // HR
      {
        path: 'employees',
        canActivate: [permissionGuard(PERMISSIONS.Employees.Read)],
        loadChildren: () => import('@features/employees/employees.routes').then(m => m.EMPLOYEES_ROUTES)
      },
      {
        path: 'departments',
        canActivate: [permissionGuard(PERMISSIONS.Departments.Read)],
        loadChildren: () => import('@features/departments/departments.routes').then(m => m.DEPARTMENTS_ROUTES)
      },
      // Settings
      {
        path: 'users',
        canActivate: [permissionGuard(PERMISSIONS.Users.Read)],
        loadChildren: () => import('@features/users/users.routes').then(m => m.USERS_ROUTES)
      },
      {
        path: 'roles',
        canActivate: [permissionGuard(PERMISSIONS.Roles.Read)],
        loadChildren: () => import('@features/roles/roles.routes').then(m => m.ROLES_ROUTES)
      },
      {
        path: 'audit-logs',
        canActivate: [permissionGuard(PERMISSIONS.AuditLogs.Read)],
        loadChildren: () => import('@features/audit-logs/audit-logs.routes').then(m => m.AUDIT_LOGS_ROUTES)
      },
      {
        path: 'webhooks',
        canActivate: [permissionGuard(PERMISSIONS.Webhooks.Manage)],
        loadChildren: () => import('@features/webhooks/webhooks.routes').then(m => m.WEBHOOKS_ROUTES)
      }
    ]
  },
  {
    path: 'auth',
    loadComponent: () => import('@layout/auth-layout/auth-layout.component').then(m => m.AuthLayoutComponent),
    children: [
      {
        path: '',
        loadChildren: () => import('@features/auth/auth.routes').then(m => m.AUTH_ROUTES)
      }
    ]
  },
  {
    path: '**',
    redirectTo: 'admin'
  }
];

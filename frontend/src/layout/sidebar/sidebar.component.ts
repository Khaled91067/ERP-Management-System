import { Component, computed, inject, input, output, signal, OnInit, DestroyRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink, RouterLinkActive, NavigationEnd } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { filter } from 'rxjs/operators';
import { AuthService } from '@core/auth/auth.service';
import { PERMISSIONS } from '@core/auth/permissions';
import { TranslationService } from '@core/i18n/translation.service';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { NavGroup } from '../models/nav.model';

@Component({
  selector: 'app-sidebar',
  imports: [RouterLink, RouterLinkActive, MatIconModule, MatTooltipModule, TranslatePipe],
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.scss'
})
export class SidebarComponent implements OnInit {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  readonly i18n = inject(TranslationService);

  readonly collapsed = input<boolean>(false);
  readonly toggleCollapse = output<void>();
  readonly navigationEnded = output<void>();

  // Set of group names that are currently expanded
  readonly expandedGroups = signal<Set<string>>(new Set([
    'Overview', 'Sales', 'Inventory', 'Purchasing', 'Finance', 'HR', 'Settings'
  ]));

  readonly navGroups: NavGroup[] = [
    {
      name: 'Overview',
      hideHeader: true,
      icon: 'dashboard',
      items: [
        { label: 'Dashboard', route: '/admin/dashboard', icon: 'dashboard' },
        { label: 'Reports', route: '/admin/reports', icon: 'assessment', permissions: [PERMISSIONS.Reports.Read] }
      ]
    },
    {
      name: 'Sales',
      icon: 'trending_up',
      items: [
        { label: 'Orders', route: '/admin/orders', icon: 'shopping_cart', permissions: [PERMISSIONS.Orders.Read] },
        { label: 'Customers', route: '/admin/customers', icon: 'people', permissions: [PERMISSIONS.Customers.Read] }
      ]
    },
    {
      name: 'Inventory',
      icon: 'inventory',
      items: [
        { label: 'Products', route: '/admin/products', icon: 'inventory_2', permissions: [PERMISSIONS.Products.Read] },
        { label: 'Categories', route: '/admin/categories', icon: 'category', permissions: [PERMISSIONS.Categories.Read] }
      ]
    },
    {
      name: 'Purchasing',
      icon: 'local_shipping',
      items: [
        { label: 'Suppliers', route: '/admin/suppliers', icon: 'store', permissions: [PERMISSIONS.Suppliers.Read] },
        { label: 'Purchase Orders', route: '/admin/purchase-orders', icon: 'receipt', permissions: [PERMISSIONS.PurchaseOrders.Read] }
      ]
    },
    {
      name: 'Finance',
      icon: 'account_balance',
      items: [
        { label: 'Invoices', route: '/admin/invoices', icon: 'request_quote', permissions: [PERMISSIONS.Invoices.Read] }
      ]
    },
    {
      name: 'HR',
      icon: 'groups',
      items: [
        { label: 'Employees', route: '/admin/employees', icon: 'badge', permissions: [PERMISSIONS.Employees.Read] },
        { label: 'Departments', route: '/admin/departments', icon: 'domain', permissions: [PERMISSIONS.Departments.Read] }
      ]
    },
    {
      name: 'Settings',
      icon: 'settings',
      items: [
        { label: 'Users', route: '/admin/users', icon: 'manage_accounts', permissions: [PERMISSIONS.Users.Read] },
        { label: 'Roles', route: '/admin/roles', icon: 'security', permissions: [PERMISSIONS.Roles.Read] },
        { label: 'Audit Logs', route: '/admin/audit-logs', icon: 'history', permissions: [PERMISSIONS.AuditLogs.Read] },
        { label: 'Webhooks', route: '/admin/webhooks', icon: 'webhook', permissions: [PERMISSIONS.Webhooks.Manage] }
      ]
    }
  ];

  private readonly authService = inject(AuthService);

  readonly filteredNavGroups = computed<NavGroup[]>(() =>
    this.navGroups
      .map(group => ({
        ...group,
        items: group.items.filter(item =>
          !item.permissions?.length || this.authService.hasAnyPermission(item.permissions)
        )
      }))
      .filter(group => group.items.length > 0)
  );

  private readonly currentUrl = signal(this.router.url);

  ngOnInit(): void {
    this.currentUrl.set(this.router.url);
    this.autoExpandActiveGroup(this.router.url);

    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe((event) => {
      const nextUrl = event.urlAfterRedirects || event.url;
      this.currentUrl.set(nextUrl);
      this.autoExpandActiveGroup(nextUrl);
      this.navigationEnded.emit();
    });
  }

  isGroupExpanded(groupName: string): boolean {
    return this.expandedGroups().has(groupName);
  }

  toggleGroup(groupName: string): void {
    this.expandedGroups.update(set => {
      const next = new Set(set);
      if (next.has(groupName)) {
        next.delete(groupName);
      } else {
        next.add(groupName);
      }
      return next;
    });
  }

  isGroupActive(group: NavGroup): boolean {
    const url = this.currentUrl();
    return group.items.some(item => url.startsWith(item.route));
  }

  private autoExpandActiveGroup(url: string): void {
    for (const group of this.navGroups) {
      if (group.items.some(item => url.startsWith(item.route))) {
        if (!this.isGroupExpanded(group.name)) {
          this.expandedGroups.update(set => {
            const next = new Set(set);
            next.add(group.name);
            return next;
          });
        }
        break;
      }
    }
  }
}

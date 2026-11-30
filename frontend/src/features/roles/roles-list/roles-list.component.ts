import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { MatTableModule } from '@angular/material/table';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatDialog } from '@angular/material/dialog';
import { MatTooltipModule } from '@angular/material/tooltip';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { RolesService } from '../roles.service';
import { Role } from '../models/role.model';
import { AuthService } from '@core/auth/auth.service';
import { PERMISSIONS } from '@core/auth/permissions';
import { TranslationService } from '@core/i18n/translation.service';
import { NotificationService } from '@core/services/notification.service';
import { PageHeaderComponent } from '@shared/components/page-header/page-header.component';
import { ConfirmationDialogComponent } from '@shared/components/confirmation-dialog/confirmation-dialog.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';

@Component({
  selector: 'app-roles-list',
  imports: [
    RouterLink,
    ReactiveFormsModule,
    MatTableModule,
    MatPaginatorModule,
    MatButtonModule,
    MatIconModule,
    MatInputModule,
    MatFormFieldModule,
    MatTooltipModule,
    PageHeaderComponent,
    TranslatePipe
  ],
  templateUrl: './roles-list.component.html',
  styleUrl: './roles-list.component.scss'
})
export class RolesListComponent implements OnInit {
  private readonly rolesService = inject(RolesService);
  private readonly notification = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);
  readonly i18n = inject(TranslationService);
  readonly authService = inject(AuthService);
  readonly permissions = PERMISSIONS;
  readonly router = inject(Router);

  readonly columns = ['id', 'name', 'permissions', 'actions'];
  readonly roles = signal<Role[]>([]);
  readonly totalItems = signal(0);
  readonly pageSize = signal(20);
  readonly pageIndex = signal(0);
  readonly isLoading = signal(false);

  readonly searchControl = new FormControl('');
  readonly maxVisiblePermissions = 3;

  ngOnInit(): void {
    this.loadRoles();

    this.searchControl.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.pageIndex.set(0);
        this.loadRoles();
      });
  }

  loadRoles(): void {
    this.isLoading.set(true);

    this.rolesService.getRoles({
      page: this.pageIndex() + 1,
      pageSize: this.pageSize(),
      search: this.searchControl.value || undefined
    }).subscribe({
      next: (result) => {
        this.roles.set(result.items);
        this.totalItems.set(result.total);
        this.isLoading.set(false);
      },
      error: () => {
        this.isLoading.set(false);
      }
    });
  }

  readonly roleRows = computed(() => {
    this.i18n.currentLang();
    return this.roles().map(role => {
      const parsed = this.getParsedPermissions(role);
      const visiblePermissions = parsed.slice(0, this.maxVisiblePermissions).map(p => this.formatPermissionLabel(p));
      const hiddenCount = Math.max(0, parsed.length - this.maxVisiblePermissions);
      const hiddenTooltip = hiddenCount > 0
        ? parsed.slice(this.maxVisiblePermissions).map(p => this.formatPermissionLabel(p)).join(', ')
        : '';

      return {
        role,
        id: role.id,
        name: role.name,
        isFullAccess: this.isFullAccess(role, parsed),
        hasNoPermissions: parsed.length === 0,
        visiblePermissions,
        hiddenCount,
        hiddenTooltip
      };
    });
  });

  getParsedPermissions(role: Role): string[] {
    if (!role.permissions) return [];
    try {
      const parsed = typeof role.permissions === 'string'
        ? JSON.parse(role.permissions)
        : role.permissions;
      return Array.isArray(parsed)
        ? parsed.filter((p): p is string => typeof p === 'string' && p.trim().length > 0)
        : [];
    } catch {
      return [];
    }
  }

  isFullAccess(role: Role, parsedPermissions?: string[]): boolean {
    if (role.name?.trim().toLowerCase() === 'administrator') {
      return true;
    }
    const totalPermissionsCount = Object.values(this.permissions).reduce(
      (sum, group) => sum + Object.keys(group).length,
      0
    );
    return (parsedPermissions ?? this.getParsedPermissions(role)).length >= totalPermissionsCount;
  }

  formatPermissionLabel(permission: string): string {
    if (!permission) return '';
    const translationKey = `roles.permissionsMap.${permission}`;
    const translated = this.i18n.translate(translationKey);
    if (translated !== translationKey) {
      return translated;
    }
    return permission
      .split('.')
      .map(part => part.replace(/([a-z])([A-Z])/g, '$1 $2'))
      .join(' ');
  }

  onPageChange(event: PageEvent): void {
    this.pageIndex.set(event.pageIndex);
    this.pageSize.set(event.pageSize);
    this.loadRoles();
  }

  deleteRole(role: Role): void {
    const dialogRef = this.dialog.open(ConfirmationDialogComponent, {
      data: {
        title: this.i18n.translate('roles.deleteTitle'),
        message: this.i18n.translate('roles.deleteMessage', { name: role.name }),
        danger: true
      }
    });

    dialogRef.afterClosed().pipe(takeUntilDestroyed(this.destroyRef)).subscribe(confirmed => {
      if (confirmed) {
        this.rolesService.deleteRole(role.id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
          next: () => {
            this.notification.success(this.i18n.translate('roles.deletedSuccess'));
            this.loadRoles();
          }
        });
      }
    });
  }
}

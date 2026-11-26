import { inject, Injectable } from '@angular/core';
import { MatSnackBar, MatSnackBarConfig } from '@angular/material/snack-bar';
import { TranslationService } from '@core/i18n/translation.service';

type NotificationType = 'success' | 'error' | 'warning';

const DEFAULT_DURATION = 4000;

/**
 * Thin wrapper around MatSnackBar for consistent, RTL/LTR-aware toast notifications.
 * Exposes simple success/error/warning helpers used across all features.
 */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly snackBar = inject(MatSnackBar);
  private readonly i18n = inject(TranslationService);

  success(message: string, duration = DEFAULT_DURATION): void {
    this.show(message, duration);
  }

  error(message: string, duration = DEFAULT_DURATION): void {
    this.show(message, duration);
  }

  warning(message: string, duration = DEFAULT_DURATION): void {
    this.show(message, duration);
  }

  private show(message: string, duration: number): void {
    const config: MatSnackBarConfig = {
      duration,
      horizontalPosition: 'end',
      verticalPosition: 'top',
      direction: this.i18n.dir(),
    };
    this.snackBar.open(message, '✕', config);
  }
}

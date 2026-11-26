import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withViewTransitions } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { Directionality } from '@angular/cdk/bidi';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { routes } from './app.routes';
import { authInterceptor } from '@core/interceptors/auth.interceptor';
import { errorInterceptor } from '@core/interceptors/error.interceptor';
import { AuthService } from '@core/auth/auth.service';
import { APP_CONFIG } from '@core/config/app-config.token';
import { AppDirectionality } from '@core/i18n/app-directionality.service';
import { LocalizedPaginatorIntl } from '@core/i18n/localized-paginator-intl.service';
import { environment } from '@env/environment';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withViewTransitions()),
    provideHttpClient(
      withInterceptors([errorInterceptor, authInterceptor])
    ),
    provideAppInitializer(() => inject(AuthService).initializeSession()),
    {
      provide: APP_CONFIG,
      useValue: environment
    },
    {
      provide: Directionality,
      useExisting: AppDirectionality
    },
    {
      provide: MatPaginatorIntl,
      useClass: LocalizedPaginatorIntl
    }
  ]
};

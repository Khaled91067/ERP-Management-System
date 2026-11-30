import { Routes } from '@angular/router';

export const WEBHOOKS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./webhooks-list/webhooks-list.component').then(m => m.WebhooksListComponent)
  }
];

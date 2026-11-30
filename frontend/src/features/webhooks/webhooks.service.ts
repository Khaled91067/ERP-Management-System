import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { map, Observable } from 'rxjs';
import { APP_CONFIG } from '@core/config/app-config.token';
import { PaginatedResult } from '@core/models/api-response.model';
import {
  CreateWebhookEndpointRequest,
  CreateWebhookEndpointResponse,
  RotateWebhookSecretResponse,
  SendTestWebhookResponse,
  UpdateWebhookEndpointRequest,
  WebhookDelivery,
  WebhookEndpoint
} from './models/webhook.model';

@Injectable({ providedIn: 'root' })
export class WebhooksService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  private get endpointsUrl(): string {
    return `${this.config.apiUrl}/webhook-endpoints`;
  }

  private get deliveriesUrl(): string {
    return `${this.config.apiUrl}/webhook-deliveries`;
  }

  getEndpoints(): Observable<WebhookEndpoint[]> {
    return this.http.get<WebhookEndpoint[]>(this.endpointsUrl);
  }

  getEndpointById(id: number): Observable<WebhookEndpoint> {
    return this.http.get<WebhookEndpoint>(`${this.endpointsUrl}/${id}`);
  }

  createEndpoint(payload: CreateWebhookEndpointRequest): Observable<CreateWebhookEndpointResponse> {
    return this.http.post<CreateWebhookEndpointResponse>(this.endpointsUrl, payload);
  }

  updateEndpoint(id: number, payload: UpdateWebhookEndpointRequest): Observable<void> {
    return this.http.put<void>(`${this.endpointsUrl}/${id}`, payload);
  }

  deleteEndpoint(id: number): Observable<void> {
    return this.http.delete<void>(`${this.endpointsUrl}/${id}`);
  }

  rotateSecret(id: number): Observable<RotateWebhookSecretResponse> {
    return this.http.post<RotateWebhookSecretResponse>(`${this.endpointsUrl}/${id}/rotate-secret`, {});
  }

  sendTest(id: number): Observable<SendTestWebhookResponse> {
    return this.http.post<SendTestWebhookResponse>(`${this.endpointsUrl}/${id}/test`, {});
  }

  getDeliveries(endpointId: number, page = 1, pageSize = 20): Observable<PaginatedResult<WebhookDelivery>> {
    const params = new HttpParams()
      .set('page', String(page))
      .set('pageSize', String(pageSize));

    return this.http
      .get<PaginatedResult<WebhookDelivery> & { totalCount?: number }>(
        `${this.endpointsUrl}/${endpointId}/deliveries`,
        { params }
      )
      .pipe(
        map(res => ({
          ...res,
          total: res.total ?? res.totalCount ?? (Array.isArray(res.items) ? res.items.length : 0),
          items: res.items ?? []
        }))
      );
  }

  retryDelivery(deliveryId: number): Observable<void> {
    return this.http.post<void>(`${this.deliveriesUrl}/${deliveryId}/retry`, {});
  }
}

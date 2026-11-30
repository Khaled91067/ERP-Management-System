export const WEBHOOK_EVENTS = [
  'order.created',
  'invoice.paid',
  'inventory.low_stock',
  'purchase_order.received'
] as const;

export type WebhookEventType = (typeof WEBHOOK_EVENTS)[number] | 'webhook.test';

export type WebhookDeliveryStatus = 'Pending' | 'Delivered' | 'Retrying' | 'Failed';

export interface WebhookEndpoint {
  id: number;
  url: string;
  description: string | null;
  eventTypes: string[];
  isEnabled: boolean;
  consecutiveFailures: number;
  disabledReason: string | null;
  createdByUserId: number | null;
  createdAt: string;
  rowVersion: string | null;
}

export interface CreateWebhookEndpointRequest {
  url: string;
  eventTypes: string[];
  description?: string | null;
  isEnabled: boolean;
}

export interface UpdateWebhookEndpointRequest {
  url: string;
  eventTypes: string[];
  description?: string | null;
  isEnabled: boolean;
  rowVersion?: string | null;
}

export interface CreateWebhookEndpointResponse {
  endpoint: WebhookEndpoint;
  signingSecret: string;
}

export interface RotateWebhookSecretResponse {
  endpointId: number;
  signingSecret: string;
}

export interface SendTestWebhookResponse {
  deliveryId: number;
  eventId: string;
}

export interface WebhookDelivery {
  id: number;
  webhookEndpointId: number;
  eventId: string;
  eventType: string;
  status: WebhookDeliveryStatus;
  attemptCount: number;
  maxAttempts: number;
  nextAttemptAt: string | null;
  lastResponseCode: number | null;
  lastError: string | null;
  createdAt: string;
  completedAt: string | null;
}

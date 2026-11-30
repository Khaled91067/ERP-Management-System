namespace ERP.Application.Features.Webhooks.DTOs;

public sealed record WebhookEndpointDto(
    int Id,
    string Url,
    string? Description,
    IReadOnlyList<string> EventTypes,
    bool IsEnabled,
    int ConsecutiveFailures,
    string? DisabledReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastModifiedAt,
    string? RowVersion = null);

public sealed record CreateWebhookEndpointResponse(
    WebhookEndpointDto Endpoint,
    string SigningSecret);

public sealed record RotateWebhookSecretResponse(
    int EndpointId,
    string SigningSecret);

public sealed record SendTestWebhookResponse(
    int DeliveryId,
    string EventId);

public sealed record WebhookDeliveryDto(
    int Id,
    int WebhookEndpointId,
    string EventId,
    string EventType,
    string Status,
    int AttemptCount,
    int MaxAttempts,
    DateTime? NextAttemptAt,
    int? LastResponseCode,
    string? LastError,
    DateTime CreatedAt,
    DateTime? CompletedAt);

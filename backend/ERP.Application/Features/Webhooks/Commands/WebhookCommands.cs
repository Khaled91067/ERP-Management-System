namespace ERP.Application.Features.Webhooks.Commands;

using ERP.Application.Features.Webhooks.DTOs;

public sealed record CreateWebhookEndpointCommand(
    string Url,
    IReadOnlyList<string> EventTypes,
    string? Description = null,
    bool IsEnabled = true) : IRequest<CreateWebhookEndpointResponse>;

public sealed record UpdateWebhookEndpointCommand(
    int Id,
    string Url,
    IReadOnlyList<string> EventTypes,
    string? Description = null,
    bool IsEnabled = true,
    string? RowVersion = null) : IRequest<bool>;

public sealed record DeleteWebhookEndpointCommand(int Id) : IRequest<bool>;

public sealed record RotateWebhookSecretCommand(int Id) : IRequest<RotateWebhookSecretResponse?>;

public sealed record SendTestWebhookCommand(int Id) : IRequest<SendTestWebhookResponse?>;

public sealed record RetryWebhookDeliveryCommand(int DeliveryId) : IRequest<bool>;

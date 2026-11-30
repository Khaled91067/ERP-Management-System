namespace ERP.Application.Features.Webhooks.Queries;

using ERP.Application.Features.Webhooks.DTOs;

public sealed record GetWebhookEndpointsQuery : IRequest<IReadOnlyList<WebhookEndpointDto>>;

public sealed record GetWebhookEndpointByIdQuery(int Id) : IRequest<WebhookEndpointDto?>;

public sealed record GetWebhookDeliveriesQuery(
    int EndpointId,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<WebhookDeliveryDto>?>;

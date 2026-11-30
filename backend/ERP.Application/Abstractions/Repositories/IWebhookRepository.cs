namespace ERP.Application.Abstractions.Repositories;

using ERP.Domain.Webhooks;

public interface IWebhookRepository : IGenericRepository<WebhookEndpoint>
{
    Task<IReadOnlyList<WebhookEndpoint>> GetAllNoTrackingAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WebhookEndpoint>> GetActiveEndpointsForEventAsync(
        string eventType,
        CancellationToken cancellationToken = default);

    Task<PagedResult<WebhookDelivery>> GetDeliveriesForEndpointNoTrackingAsync(
        int endpointId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<WebhookDelivery?> GetDeliveryByIdAsync(int deliveryId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WebhookDelivery>> GetDueDeliveriesAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default);

    void AddDelivery(WebhookDelivery delivery);
}

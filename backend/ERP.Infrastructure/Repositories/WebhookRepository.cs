namespace ERP.Infrastructure.Repositories;

using ERP.Application.Common.Models;
using ERP.Domain.Webhooks;

public sealed class WebhookRepository : GenericRepository<WebhookEndpoint>, IWebhookRepository
{
    public WebhookRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<WebhookEndpoint>> GetAllNoTrackingAsync(CancellationToken cancellationToken = default)
    {
        return await _context.WebhookEndpoints
            .AsNoTracking()
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WebhookEndpoint>> GetActiveEndpointsForEventAsync(
        string eventType,
        CancellationToken cancellationToken = default)
    {
        var enabledEndpoints = await _context.WebhookEndpoints
            .AsNoTracking()
            .Where(e => e.IsEnabled)
            .ToListAsync(cancellationToken);

        return enabledEndpoints
            .Where(e => e.SubscribesTo(eventType))
            .ToList();
    }

    public async Task<PagedResult<WebhookDelivery>> GetDeliveriesForEndpointNoTrackingAsync(
        int endpointId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var query = _context.WebhookDeliveries
            .AsNoTracking()
            .Where(d => d.WebhookEndpointId == endpointId);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<WebhookDelivery>(items, totalCount, normalizedPage, normalizedPageSize);
    }

    public async Task<WebhookDelivery?> GetDeliveryByIdAsync(
        int deliveryId,
        CancellationToken cancellationToken = default)
    {
        return await _context.WebhookDeliveries
            .Include(d => d.WebhookEndpoint)
            .FirstOrDefaultAsync(d => d.Id == deliveryId, cancellationToken);
    }

    public async Task<IReadOnlyList<WebhookDelivery>> GetDueDeliveriesAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        return await _context.WebhookDeliveries
            .Include(d => d.WebhookEndpoint)
            .Where(d =>
                (d.Status == WebhookDeliveryStatus.Pending || d.Status == WebhookDeliveryStatus.Retrying)
                && d.NextAttemptAt != null
                && d.NextAttemptAt <= utcNow)
            .OrderBy(d => d.NextAttemptAt)
            .ThenBy(d => d.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public void AddDelivery(WebhookDelivery delivery)
    {
        _context.WebhookDeliveries.Add(delivery);
    }
}

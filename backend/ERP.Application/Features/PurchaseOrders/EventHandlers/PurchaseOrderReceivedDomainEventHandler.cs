namespace ERP.Application.Features.PurchaseOrders.EventHandlers;

using ERP.Application.Abstractions.Messaging;
using ERP.Domain.Purchasing.PurchaseOrders;

public sealed class PurchaseOrderReceivedDomainEventHandler(
    IPurchaseOrderRepository purchaseOrderRepository,
    IProductRepository productRepository)
    : IDomainEventHandler<PurchaseOrderReceivedDomainEvent>
{
    public async Task Handle(
        DomainEventNotification<PurchaseOrderReceivedDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var purchaseOrder = await purchaseOrderRepository
            .GetByIdWithLinesAsync(domainEvent.PurchaseOrderId, cancellationToken);

        if (purchaseOrder is null)
            throw new NotFoundException("PurchaseOrder", domainEvent.PurchaseOrderId);

        var productIds = purchaseOrder.PurchaseOrderLines.Select(l => l.ProductId).Distinct().ToList();
        var products = await productRepository.GetByIdsAsync(productIds, cancellationToken);
        var productMap = products.ToDictionary(p => p.Id);

        foreach (var line in purchaseOrder.PurchaseOrderLines)
        {
            if (!productMap.TryGetValue(line.ProductId, out var product))
                throw new NotFoundException("Product", line.ProductId);

            product.IncreaseStock(line.Quantity);
        }
    }
}

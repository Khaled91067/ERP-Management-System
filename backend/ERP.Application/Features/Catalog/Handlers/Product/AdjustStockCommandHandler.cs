
namespace ERP.Application.Features.Catalog.Handlers;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Abstractions.Webhooks;
using ERP.Application.Common.Caching;
using ERP.Application.Features.Catalog.Commands;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Notifications;
using ERP.Domain.Webhooks;

using MediatR;

public sealed class AdjustStockCommandHandler : IRequestHandler<AdjustStockCommand, bool>
{
    private readonly IProductRepository _productRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly INotificationDispatcher _notificationDispatcher;
    private readonly IWebhookEventPublisher? _webhookEventPublisher;

    public AdjustStockCommandHandler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        INotificationDispatcher notificationDispatcher,
        IWebhookEventPublisher? webhookEventPublisher = null)
    {
        _productRepository = productRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _notificationDispatcher = notificationDispatcher;
        _webhookEventPublisher = webhookEventPublisher;
    }

    public async Task<bool> Handle(AdjustStockCommand request, CancellationToken cancellationToken)
    {
        var product = await _productRepository.GetByIdAsync(request.ProductId, cancellationToken);

        if (product is null)
            return false;

        if (request.QuantityChange > 0)
            product.IncreaseStock(request.QuantityChange);
        else if (request.QuantityChange < 0)
            product.DecreaseStock(Math.Abs(request.QuantityChange));

        _productRepository.Update(product);

        var isLowStock = product.ReorderLevel > 0 && product.StockQuantity <= product.ReorderLevel;
        if (isLowStock && _webhookEventPublisher is not null)
        {
            await _webhookEventPublisher.EnqueueAsync(
                WebhookEventTypes.InventoryLowStock,
                new
                {
                    productId = product.Id,
                    name = product.Name,
                    sku = product.Sku,
                    stockQuantity = product.StockQuantity,
                    reorderLevel = product.ReorderLevel,
                    quantityChange = request.QuantityChange,
                },
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync(CacheKeys.Catalog.ProductById(product.Id), cancellationToken);
        await _cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.ProductsPrefix(), cancellationToken);

        if (isLowStock)
        {
            await _notificationDispatcher.NotifyUsersWithPermissionAsync(
                Permissions.PurchaseOrders.Write,
                NotificationType.LowStock,
                $"Low Stock: {product.Name}",
                $"{product.Name} (SKU: {product.Sku}) is down to {product.StockQuantity} units (reorder level: {product.ReorderLevel}).",
                actionRoute: "/products",
                referenceKey: $"low-stock-{product.Id}",
                cancellationToken);
        }

        return true;
    }
}


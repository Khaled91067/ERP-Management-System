
namespace ERP.Application.Features.Sales.Handlers;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Abstractions.Webhooks;
using ERP.Application.Common.Caching;
using ERP.Application.Features.Sales.Commands;
using ERP.Domain.Catalog.Products;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Notifications;
using ERP.Domain.Sales.Customers;
using ERP.Domain.Sales.Orders;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Webhooks;

using MediatR;

public sealed class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, int>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IGenericRepository<Customer> _customerRepository;
    private readonly IProductRepository _productRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly INotificationDispatcher _notificationDispatcher;
    private readonly IWebhookEventPublisher? _webhookEventPublisher;

    public CreateOrderCommandHandler(
        IOrderRepository orderRepository,
        IGenericRepository<Customer> customerRepository,
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        INotificationDispatcher notificationDispatcher,
        IWebhookEventPublisher? webhookEventPublisher = null)
    {
        _orderRepository = orderRepository;
        _customerRepository = customerRepository;
        _productRepository = productRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _notificationDispatcher = notificationDispatcher;
        _webhookEventPublisher = webhookEventPublisher;
    }

    public async Task<int> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var customer = await _customerRepository.GetByIdAsync(request.CustomerId, cancellationToken);
        if (customer is null)
            throw new NotFoundException("Customer", request.CustomerId);

        var order = new Order(
            request.CustomerId,
            request.PaymentMethod,
            request.ShippingAddress);

        var productIds = request.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await _productRepository.GetByIdsAsync(productIds, cancellationToken);
        var productMap = products.ToDictionary(p => p.Id);

        Dictionary<int, Product> lowStockProducts = [];

        foreach (var line in request.Lines)
        {
            if (!productMap.TryGetValue(line.ProductId, out var product) || product.IsDeleted)
                throw new NotFoundException("Product", line.ProductId);

            // Deduct stock
            product.DecreaseStock(line.Quantity);
            _productRepository.Update(product);

            if (product.ReorderLevel > 0 && product.StockQuantity <= product.ReorderLevel)
            {
                lowStockProducts[product.Id] = product;
            }

            // Add line to order using authoritative catalog unit price
            order.AddLine(
                line.ProductId,
                line.Quantity,
                product.UnitPrice.Amount,
                line.DiscountPercentage);
        }

        _orderRepository.Add(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (_webhookEventPublisher is not null)
        {
            await _webhookEventPublisher.EnqueueAsync(
                WebhookEventTypes.OrderCreated,
                new
                {
                    orderId = order.Id,
                    customerId = order.CustomerId,
                    totalAmount = order.TotalAmount.Amount,
                    orderDate = order.OrderDate,
                    lineCount = order.OrderLines.Count
                },
                cancellationToken);

            foreach (var product in lowStockProducts.Values)
            {
                await _webhookEventPublisher.EnqueueAsync(
                    WebhookEventTypes.InventoryLowStock,
                    new
                    {
                        productId = product.Id,
                        name = product.Name,
                        sku = product.Sku,
                        stockQuantity = product.StockQuantity,
                        reorderLevel = product.ReorderLevel
                    },
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await _cacheService.RemoveByPrefixAsync(CacheKeys.Sales.OrdersPrefix(), cancellationToken);
        await _cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.ProductsPrefix(), cancellationToken);
        foreach (var line in request.Lines)
        {
            await _cacheService.RemoveAsync(CacheKeys.Catalog.ProductById(line.ProductId), cancellationToken);
        }

        foreach (var product in lowStockProducts.Values)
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

        return order.Id;
    }
}



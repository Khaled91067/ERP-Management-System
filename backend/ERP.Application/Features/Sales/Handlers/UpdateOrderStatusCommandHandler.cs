namespace ERP.Application.Features.Sales.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Concurrency;
using ERP.Application.Features.Sales.Commands;
using ERP.Domain.Sales.Orders;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class UpdateOrderStatusCommandHandler : IRequestHandler<UpdateOrderStatusCommand, bool>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IProductRepository _productRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;

    public UpdateOrderStatusCommandHandler(
        IOrderRepository orderRepository,
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService)
    {
        _orderRepository = orderRepository;
        _productRepository = productRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
    }

    public async Task<bool> Handle(UpdateOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdWithLinesAsync(request.OrderId, cancellationToken);
        if (order is null)
            return false;

        RowVersionHelper.ApplyIfPresent(_orderRepository, order, request.RowVersion);

        switch (request.Status)
        {
            case OrderStatus.Shipped:
                order.Ship();
                break;
            case OrderStatus.Delivered:
                order.Deliver();
                break;
            case OrderStatus.Cancelled:
                order.Cancel();
                var productIds = order.OrderLines.Select(l => l.ProductId).Distinct().ToList();
                var products = await _productRepository.GetByIdsAsync(productIds, cancellationToken);
                var productMap = products.ToDictionary(p => p.Id);

                foreach (var line in order.OrderLines)
                {
                    if (productMap.TryGetValue(line.ProductId, out var product))
                    {
                        product.IncreaseStock(line.Quantity);
                        _productRepository.Update(product);
                    }
                }
                break;
            default:
                throw new BusinessRuleValidationException($"Unsupported status transition to {request.Status}");
        }

        _orderRepository.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync(CacheKeys.Sales.OrderById(order.Id), cancellationToken);
        await _cacheService.RemoveByPrefixAsync(CacheKeys.Sales.OrdersPrefix(), cancellationToken);

        if (request.Status == OrderStatus.Cancelled)
        {
            await _cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.ProductsPrefix(), cancellationToken);
            foreach (var line in order.OrderLines)
            {
                await _cacheService.RemoveAsync(CacheKeys.Catalog.ProductById(line.ProductId), cancellationToken);
            }
        }

        return true;
    }
}

namespace ERP.Application.Features.PurchaseOrders.Handlers;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Features.PurchaseOrders.Commands;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class CreatePurchaseOrderCommandHandler : IRequestHandler<CreatePurchaseOrderCommand, int>
{
    private readonly IPurchaseOrderRepository _purchaseOrderRepository;
    private readonly ISupplierRepository _supplierRepository;
    private readonly IProductRepository _productRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;

    public CreatePurchaseOrderCommandHandler(
        IPurchaseOrderRepository purchaseOrderRepository,
        ISupplierRepository supplierRepository,
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService)
    {
        _purchaseOrderRepository = purchaseOrderRepository;
        _supplierRepository = supplierRepository;
        _productRepository = productRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
    }

    public async Task<int> Handle(
        CreatePurchaseOrderCommand request,
        CancellationToken cancellationToken)
    {
        var supplier = await _supplierRepository.GetByIdAsync(request.SupplierId, cancellationToken);
        if (supplier is null || supplier.IsDeleted)
            throw new NotFoundException("Supplier", request.SupplierId);

        var purchaseOrder = new PurchaseOrder(
            request.SupplierId,
            request.ExpectedDelivery);

        var productIds = request.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await _productRepository.GetByIdsAsync(productIds, cancellationToken);
        var productMap = products.ToDictionary(p => p.Id);

        foreach (var line in request.Lines)
        {
            if (!productMap.TryGetValue(line.ProductId, out var product) || product.IsDeleted)
                throw new NotFoundException("Product", line.ProductId);

            purchaseOrder.AddLine(
                line.ProductId,
                line.Quantity,
                line.UnitCost);
        }

        _purchaseOrderRepository.Add(purchaseOrder);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        await _cacheService.RemoveByPrefixAsync(CacheKeys.Purchasing.PurchaseOrdersPrefix(), cancellationToken);

        return purchaseOrder.Id;
    }
}


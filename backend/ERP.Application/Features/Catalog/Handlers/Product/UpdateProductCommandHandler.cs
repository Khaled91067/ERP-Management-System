namespace ERP.Application.Features.Catalog.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Concurrency;
using ERP.Application.Features.Catalog.Commands;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class UpdateProductCommandHandler(
    IProductRepository productRepository,
    ICategoryRepository categoryRepository,
    IUnitOfWork unitOfWork,
    ICacheService cacheService) : IRequestHandler<UpdateProductCommand, bool>
{
    public async Task<bool> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.Id, cancellationToken);
        if (product is null) return false;
        if (request.UnitPrice < 0 || request.CostPrice < 0 || request.ReorderLevel < 0)
            throw new BusinessRuleValidationException("Prices and reorder level cannot be negative.");
        if (await categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken) is null)
            throw new NotFoundException("Category", request.CategoryId);

        var existing = await productRepository.GetBySkuAsync(request.Sku.Trim(), cancellationToken);
        if (existing is not null && existing.Id != product.Id)
            throw new ConflictException("A product with this SKU already exists.");

        RowVersionHelper.ApplyIfPresent(productRepository, product, request.RowVersion);

        product.UpdateDetails(
            request.Name,
            request.Sku,
            request.CategoryId,
            request.UnitPrice,
            request.CostPrice,
            request.ReorderLevel);

        productRepository.Update(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(CacheKeys.Catalog.ProductById(product.Id), cancellationToken);
        await cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.ProductsPrefix(), cancellationToken);
        await cacheService.RemoveByPrefixAsync(CacheKeys.Sales.OrdersPrefix(), cancellationToken);

        return true;
    }
}

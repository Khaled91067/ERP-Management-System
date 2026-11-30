
namespace ERP.Application.Features.Catalog.Handlers;

using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Concurrency;
using ERP.Application.Features.Catalog.DTOs;
using ERP.Application.Features.Catalog.Queries;

using MediatR;

using Microsoft.Extensions.Options;

public sealed class GetProductByIdQueryHandler(
    IProductRepository productRepository,
    ICacheService cacheService,
    IOptions<CacheSettings> cacheSettings)
    : IRequestHandler<GetProductByIdQuery, ProductDto?>
{
    public async Task<ProductDto?> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.Catalog.ProductById(request.Id);
        var expiration = TimeSpan.FromMinutes(cacheSettings.Value.FrequentDataExpirationMinutes);

        return await cacheService.GetOrCreateAsync(
            cacheKey,
            async (ct) =>
            {
                var product = await productRepository.GetByIdWithCategoryNoTrackingAsync(request.Id, ct);
                return product is null
                    ? null
                    : new ProductDto(
                        product.Id,
                        product.Name,
                        product.Sku,
                        product.CategoryId,
                        product.Category?.Name ?? string.Empty,
                        product.UnitPrice.Amount,
                        product.CostPrice.Amount,
                        product.StockQuantity,
                        product.ReorderLevel,
                        RowVersionHelper.Encode(product.RowVersion));
            },
            expiration,
            cancellationToken);
    }
}

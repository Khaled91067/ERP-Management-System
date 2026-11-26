
namespace ERP.Application.Features.Catalog.Handlers;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Features.Catalog.Commands;

using MediatR;

public sealed class AdjustStockCommandHandler : IRequestHandler<AdjustStockCommand, bool>
{
    private readonly IProductRepository _productRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;

    public AdjustStockCommandHandler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService)
    {
        _productRepository = productRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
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
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync(CacheKeys.Catalog.ProductById(product.Id), cancellationToken);
        await _cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.ProductsPrefix(), cancellationToken);

        return true;
    }
}


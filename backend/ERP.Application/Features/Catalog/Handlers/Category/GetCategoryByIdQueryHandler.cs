
namespace ERP.Application.Features.Catalog.Handlers;

using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Features.Catalog.DTOs;
using ERP.Application.Features.Catalog.Queries;

using MediatR;

using Microsoft.Extensions.Options;

public sealed class GetCategoryByIdQueryHandler(
    ICategoryRepository categoryRepository,
    ICacheService cacheService,
    IOptions<CacheSettings> cacheSettings)
    : IRequestHandler<GetCategoryByIdQuery, CategoryDto?>
{
    public async Task<CategoryDto?> Handle(GetCategoryByIdQuery request, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.Catalog.CategoryById(request.Id);
        var expiration = TimeSpan.FromMinutes(cacheSettings.Value.ReferenceDataExpirationMinutes);

        return await cacheService.GetOrCreateAsync(
            cacheKey,
            async (ct) =>
            {
                var category = await categoryRepository.GetByIdNoTrackingAsync(request.Id, ct);
                return category is null ? null : new CategoryDto(category.Id, category.Name);
            },
            expiration,
            cancellationToken);
    }
}

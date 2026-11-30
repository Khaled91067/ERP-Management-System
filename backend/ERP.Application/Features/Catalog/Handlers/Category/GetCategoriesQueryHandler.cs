
namespace ERP.Application.Features.Catalog.Handlers;

using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Models;
using ERP.Application.Features.Catalog.DTOs;
using ERP.Application.Features.Catalog.Queries;
using ERP.Domain.Catalog.Categories;

using MediatR;

using Microsoft.Extensions.Options;

public sealed class GetCategoriesQueryHandler(
    ICategoryRepository categoryRepository,
    ICacheService cacheService,
    IOptions<CacheSettings> cacheSettings)
    : IRequestHandler<GetCategoriesQuery, PagedResult<CategoryDto>>
{
    public async Task<PagedResult<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = PagedResult<CategoryDto>.NormalizePaging(request.Page, request.PageSize);
        var searchPart = !string.IsNullOrWhiteSpace(request.Search) ? request.Search.Trim() : "none";
        var cacheKey = CacheKeys.Catalog.CategoriesList(searchPart, page, pageSize);
        var expiration = TimeSpan.FromMinutes(cacheSettings.Value.ReferenceDataExpirationMinutes);

        return await cacheService.GetOrCreateAsync(
            cacheKey,
            async (ct) =>
            {
                var options = new QueryOptions<Category> 
                { 
                    AsNoTracking = true,
                    OrderBy = q => Queryable.OrderBy(q, c => c.Name)
                };

                if (!string.IsNullOrWhiteSpace(request.Search))
                {
                    var search = request.Search.Trim();
                    options.Filters.Add(c => c.Name.Contains(search));
                }

                var pagedCategories = await categoryRepository.GetPagedAsync(options, page, pageSize, ct);

                return pagedCategories.Map(category => new CategoryDto(
                    category.Id,
                    category.Name));
            },
            expiration,
            cancellationToken);
    }
}

namespace ERP.Application.Features.Suppliers.Handlers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Models;
using ERP.Application.Features.Suppliers.DTOs;
using ERP.Application.Features.Suppliers.Queries;

using MediatR;

using Microsoft.Extensions.Options;

public sealed class GetSuppliersQueryHandler : IRequestHandler<GetSuppliersQuery, PagedResult<SupplierDto>>
{
    private readonly ISupplierRepository _supplierRepository;
    private readonly ICacheService _cacheService;
    private readonly IOptions<CacheSettings> _cacheSettings;

    public GetSuppliersQueryHandler(
        ISupplierRepository supplierRepository,
        ICacheService cacheService,
        IOptions<CacheSettings> cacheSettings)
    {
        _supplierRepository = supplierRepository;
        _cacheService = cacheService;
        _cacheSettings = cacheSettings;
    }

    public async Task<PagedResult<SupplierDto>> Handle(GetSuppliersQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = PagedResult<SupplierDto>.NormalizePaging(request.Page, request.PageSize);
        var searchPart = !string.IsNullOrWhiteSpace(request.Search) ? request.Search.Trim() : "none";
        var cacheKey = CacheKeys.Purchasing.SuppliersList(searchPart, page, pageSize);
        var expiration = TimeSpan.FromMinutes(_cacheSettings.Value.PaginatedListExpirationMinutes);

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async (ct) =>
            {
                var pagedSuppliers = await _supplierRepository.GetPagedBySearchAsync(request.Search, page, pageSize, ct);

                return pagedSuppliers.Map(s => new SupplierDto(
                    s.Id,
                    s.CompanyName,
                    s.ContactName,
                    s.Email.Value,
                    s.Phone,
                    s.PaymentTerms));
            },
            expiration,
            cancellationToken);
    }
}

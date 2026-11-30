namespace ERP.Application.Features.HR.Handlers;

using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Models;
using ERP.Application.Features.HR.Dtos;
using ERP.Application.Features.HR.Queries;

using MediatR;

using Microsoft.Extensions.Options;

public sealed class GetDepartmentsQueryHandler : IRequestHandler<GetDepartmentsQuery, PagedResult<DepartmentDto>>
{
    private readonly IDepartmentRepository _departmentRepository;
    private readonly ICacheService _cacheService;
    private readonly IOptions<CacheSettings> _cacheSettings;

    public GetDepartmentsQueryHandler(
        IDepartmentRepository departmentRepository,
        ICacheService cacheService,
        IOptions<CacheSettings> cacheSettings)
    {
        _departmentRepository = departmentRepository;
        _cacheService = cacheService;
        _cacheSettings = cacheSettings;
    }

    public async Task<PagedResult<DepartmentDto>> Handle(GetDepartmentsQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = PagedResult<DepartmentDto>.NormalizePaging(request.Page, request.PageSize);
        if (!string.IsNullOrWhiteSpace(request.Search) || page > 5)
        {
            return await _departmentRepository.GetPagedWithEmployeeCountAsync(
                request.Search,
                page,
                pageSize,
                cancellationToken);
        }

        var cacheKey = CacheKeys.HR.DepartmentsList("none", page, pageSize);
        var expiration = TimeSpan.FromMinutes(_cacheSettings.Value.ReferenceDataExpirationMinutes);

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            ct => _departmentRepository.GetPagedWithEmployeeCountAsync(null, page, pageSize, ct),
            expiration,
            cancellationToken);
    }
}



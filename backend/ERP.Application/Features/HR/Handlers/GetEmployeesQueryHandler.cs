namespace ERP.Application.Features.HR.Handlers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Models;
using ERP.Application.Features.HR.Dtos;
using ERP.Application.Features.HR.Queries;

using MediatR;

using Microsoft.Extensions.Options;

public sealed class GetEmployeesQueryHandler : IRequestHandler<GetEmployeesQuery, PagedResult<EmployeeDto>>
{
    private readonly IEmployeeRepository _employeeRepository;
    private readonly ICacheService _cacheService;
    private readonly IOptions<CacheSettings> _cacheSettings;

    public GetEmployeesQueryHandler(
        IEmployeeRepository employeeRepository,
        ICacheService cacheService,
        IOptions<CacheSettings> cacheSettings)
    {
        _employeeRepository = employeeRepository;
        _cacheService = cacheService;
        _cacheSettings = cacheSettings;
    }

    public async Task<PagedResult<EmployeeDto>> Handle(GetEmployeesQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = PagedResult<EmployeeDto>.NormalizePaging(request.Page, request.PageSize);
        var depPart = request.DepartmentId.HasValue ? request.DepartmentId.Value.ToString() : "all";
        var searchPart = !string.IsNullOrWhiteSpace(request.Search) ? request.Search.Trim() : "none";
        var cacheKey = CacheKeys.HR.EmployeesList(depPart, searchPart, page, pageSize);
        var expiration = TimeSpan.FromMinutes(_cacheSettings.Value.PaginatedListExpirationMinutes);

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async (ct) =>
            {
                var pagedEmployees = await _employeeRepository.GetPagedBySearchAsync(request.DepartmentId, request.Search, page, pageSize, ct);

                return pagedEmployees.Map(employee => new EmployeeDto(
                    employee.Id,
                    employee.FirstName,
                    employee.LastName,
                    employee.Email.Value,
                    employee.Phone,
                    employee.DepartmentId,
                    employee.Department?.Name ?? string.Empty,
                    employee.Position,
                    employee.HireDate,
                    employee.Salary.Amount));
            },
            expiration,
            cancellationToken);
    }
}

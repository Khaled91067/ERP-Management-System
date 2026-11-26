namespace ERP.Application.Features.Identity.Handlers;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Application.Features.Identity.DTOs;
using ERP.Application.Features.Identity.Queries;

using MediatR;

public sealed class GetRolesQueryHandler(IRoleRepository roleRepository)
    : IRequestHandler<GetRolesQuery, PagedResult<RoleDto>>
{
    public Task<PagedResult<RoleDto>> Handle(GetRolesQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = PagedResult<RoleDto>.NormalizePaging(request.Page, request.PageSize);
        var options = new QueryOptions<RoleDto>
        {
            AsNoTracking = true,
            OrderBy = q => q.OrderBy(r => r.Name)
        };

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            options.Filters.Add(r => r.Name.Contains(search));
        }

        return roleRepository.GetPagedAsync(options, page, pageSize, cancellationToken);
    }
}

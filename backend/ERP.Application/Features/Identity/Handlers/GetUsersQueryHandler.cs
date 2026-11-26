namespace ERP.Application.Features.Identity.Handlers;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Application.Features.Identity.DTOs;
using ERP.Application.Features.Identity.Queries;

using MediatR;

public sealed class GetUsersQueryHandler(IUserRepository userRepository)
    : IRequestHandler<GetUsersQuery, PagedResult<UserDto>>
{
    public Task<PagedResult<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = PagedResult<UserDto>.NormalizePaging(request.Page, request.PageSize);
        var options = new QueryOptions<UserDto>
        {
            AsNoTracking = true,
            OrderBy = q => q.OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
        };

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            options.Filters.Add(u =>
                u.FirstName.Contains(search) ||
                u.LastName.Contains(search) ||
                u.Email.Contains(search));
        }

        return userRepository.GetPagedAsync(options, page, pageSize, cancellationToken);
    }
}

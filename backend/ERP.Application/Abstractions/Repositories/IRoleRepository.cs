namespace ERP.Application.Abstractions.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Models;
using ERP.Application.Features.Identity.DTOs;

public interface IRoleRepository
{
    Task<PagedResult<RoleDto>> GetPagedAsync(
        QueryOptions<RoleDto>? options = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<RoleDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<int> CreateAsync(
        string name,
        string permissions,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        int id,
        string name,
        string permissions,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

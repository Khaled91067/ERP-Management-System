namespace ERP.Application.Abstractions.Repositories;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Models;
using ERP.Application.Features.Identity.DTOs;

public interface IUserRepository
{
    Task<PagedResult<UserDto>> GetPagedAsync(
        QueryOptions<UserDto>? options = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<UserDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<int> CreateAsync(
        string firstName,
        string lastName,
        string email,
        string password,
        int roleId,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateProfileAsync(
        int id,
        string firstName,
        string lastName,
        string email,
        CancellationToken cancellationToken = default);

    Task<bool> ChangeRoleAsync(
        int id,
        int roleId,
        CancellationToken cancellationToken = default);

    Task<bool> SoftDeleteAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetRoleNamesAsync(int userId, CancellationToken cancellationToken = default);

    Task<int> CountActiveUsersInRoleAsync(string roleName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<int>> GetActiveUserIdsInRoleAsync(int roleId, CancellationToken cancellationToken = default);
}

namespace ERP.Infrastructure.Repositories;

using ERP.Application.Abstractions.Authentication;
using ERP.Application.Common.Models;
using ERP.Application.Features.Identity.DTOs;
using ERP.Domain.Shared.Exceptions;

using Microsoft.AspNetCore.Identity;

public sealed class RoleRepository : IRoleRepository
{
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly AppDbContext _context;
    private readonly IUserSecurityStampCache _securityStampCache;

    public RoleRepository(
        RoleManager<ApplicationRole> roleManager,
        AppDbContext context,
        IUserSecurityStampCache securityStampCache)
    {
        _roleManager = roleManager;
        _context = context;
        _securityStampCache = securityStampCache;
    }

    public Task<PagedResult<RoleDto>> GetPagedAsync(
        QueryOptions<RoleDto>? options = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ApplicationRole> query = _roleManager.Roles;

        if (options?.AsNoTracking == true)
        {
            query = query.AsNoTracking();
        }

        var projected = query.Select(r => new RoleDto
        {
            Id = r.Id,
            Name = r.Name ?? string.Empty,
            Permissions = r.Permissions
        });
        return projected.ToPagedResultAsync(options, page, pageSize, cancellationToken);
    }

    public Task<RoleDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return _roleManager.Roles
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RoleDto
            {
                Id = r.Id,
                Name = r.Name ?? string.Empty,
                Permissions = r.Permissions
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<int> CreateAsync(string name, string permissions, CancellationToken cancellationToken = default)
    {
        var trimmedName = name.Trim();
        if (await _roleManager.FindByNameAsync(trimmedName) is not null)
            throw new ConflictException("A role with this name already exists.");

        var role = new ApplicationRole { Name = trimmedName };
        role.UpdatePermissions(permissions);

        (await _roleManager.CreateAsync(role)).EnsureSucceeded();
        return role.Id;
    }

    public async Task<bool> UpdateAsync(
        int id,
        string name,
        string permissions,
        CancellationToken cancellationToken = default)
    {
        var role = await _roleManager.FindByIdAsync(id.ToString());
        if (role is null)
            return false;

        var trimmedName = name.Trim();
        var existing = await _roleManager.FindByNameAsync(trimmedName);
        if (existing is not null && existing.Id != role.Id)
            throw new ConflictException("A role with this name already exists.");

        var previousName = role.Name;
        var previousPermissions = role.Permissions;

        role.Name = trimmedName;
        role.UpdatePermissions(permissions);

        (await _roleManager.UpdateAsync(role)).EnsureSucceeded();

        var changed = !string.Equals(previousName, role.Name, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(previousPermissions, role.Permissions, StringComparison.Ordinal);

        if (changed)
        {
            var userIds = await (
                from ur in _context.UserRoles
                join u in _context.Users on ur.UserId equals u.Id
                where ur.RoleId == role.Id && u.IsActive && !u.IsDeleted
                select u.Id)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (userIds.Count > 0)
            {
                var newStamp = Guid.NewGuid().ToString();
                await _context.Users
                    .Where(u => userIds.Contains(u.Id))
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(u => u.SecurityStamp, newStamp),
                        cancellationToken);

                _securityStampCache.InvalidateUsers(userIds);
            }
        }

        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var role = await _roleManager.FindByIdAsync(id.ToString());
        if (role is null)
            return false;

        var hasUsers = await (
            from ur in _context.UserRoles
            join u in _context.Users on ur.UserId equals u.Id
            where ur.RoleId == role.Id
            select ur.UserId).AnyAsync(cancellationToken);

        if (hasUsers)
            throw new BusinessRuleValidationException("A role assigned to users cannot be deleted.");

        (await _roleManager.DeleteAsync(role)).EnsureSucceeded();
        return true;
    }
}

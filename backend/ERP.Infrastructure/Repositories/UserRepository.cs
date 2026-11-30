namespace ERP.Infrastructure.Repositories;

using System.Text.Json;

using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Common;
using ERP.Application.Common.Models;
using ERP.Application.Features.Identity.DTOs;
using ERP.Domain.AuditLogs;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Shared.ValueObjects;

using Microsoft.AspNetCore.Identity;

public sealed class UserRepository : IUserRepository
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly AppDbContext _context;
    private readonly IUserSecurityStampCache _securityStampCache;
    private readonly ICurrentUserService _currentUserService;

    public UserRepository(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        AppDbContext context,
        IUserSecurityStampCache securityStampCache,
        ICurrentUserService currentUserService)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _securityStampCache = securityStampCache;
        _currentUserService = currentUserService;
    }

    public Task<PagedResult<UserDto>> GetPagedAsync(
        QueryOptions<UserDto>? options = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ApplicationUser> query = _context.Users;

        if (options?.AsNoTracking == true)
        {
            query = query.AsNoTracking();
        }

        return ProjectUsers(query).ToPagedResultAsync(options, page, pageSize, cancellationToken);
    }

    public Task<UserDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return ProjectUsers(_context.Users.AsNoTracking().Where(u => u.Id == id))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<int> CreateAsync(
        string firstName,
        string lastName,
        string email,
        string password,
        int roleId,
        CancellationToken cancellationToken = default)
    {
        var emailVo = new Email(email);

        if (await _userManager.FindByEmailAsync(emailVo.Value) is not null)
            throw new ConflictException("Email is already registered.");

        var role = await _roleManager.FindByIdAsync(roleId.ToString());
        if (role is null)
            throw new NotFoundException("Role", roleId);

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var user = new ApplicationUser
        {
            UserName = emailVo.Value,
            Email = emailVo.Value,
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            EmailConfirmed = true,
            IsActive = true
        };

        (await _userManager.CreateAsync(user, password)).EnsureSucceeded();
        (await _userManager.AddToRoleAsync(user, role.Name!)).EnsureSucceeded();

        await transaction.CommitAsync(cancellationToken);
        return user.Id;
    }

    public async Task<bool> UpdateProfileAsync(
        int id,
        string firstName,
        string lastName,
        string email,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null)
            return false;

        var emailVo = new Email(email);

        var existing = await _userManager.FindByEmailAsync(emailVo.Value);
        if (existing is not null && existing.Id != user.Id)
            throw new ConflictException("Email is already registered.");

        var emailChanged = !string.Equals(user.Email, emailVo.Value, StringComparison.OrdinalIgnoreCase);

        user.FirstName = firstName.Trim();
        user.LastName = lastName.Trim();
        user.Email = emailVo.Value;
        user.UserName = emailVo.Value;

        (await _userManager.UpdateAsync(user)).EnsureSucceeded();

        if (emailChanged)
        {
            (await _userManager.UpdateSecurityStampAsync(user)).EnsureSucceeded();
            _securityStampCache.InvalidateUser(user.Id);
        }

        return true;
    }

    public async Task<bool> ChangeRoleAsync(int id, int roleId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null)
            return false;

        var role = await _roleManager.FindByIdAsync(roleId.ToString());
        if (role is null)
            throw new NotFoundException("Role", roleId);

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Count > 0)
        {
            (await _userManager.RemoveFromRolesAsync(user, currentRoles)).EnsureSucceeded();
        }

        (await _userManager.AddToRoleAsync(user, role.Name!)).EnsureSucceeded();
        (await _userManager.UpdateSecurityStampAsync(user)).EnsureSucceeded();

        var changesJson = JsonSerializer.Serialize(
            new Dictionary<string, AuditFieldDiff>
            {
                ["Role"] = new()
                {
                    Old = currentRoles.Count > 0 ? string.Join(", ", currentRoles) : null,
                    New = role.Name
                }
            },
            AuditTrailBuilder.JsonOptions);

        var actorId = string.IsNullOrWhiteSpace(_currentUserService.UserId) ? null : _currentUserService.UserId.Trim();
        var actorName = !string.IsNullOrWhiteSpace(_currentUserService.UserName)
            ? _currentUserService.UserName.Trim()
            : actorId ?? "System";

        _context.AuditLogs.Add(AuditLog.Create(
            actorId,
            actorName,
            AuditActions.Updated,
            "User",
            user.Id.ToString(),
            changesJson,
            DateTime.UtcNow));

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _securityStampCache.InvalidateUser(user.Id);
        return true;
    }

    public async Task<bool> SoftDeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null)
            return false;

        user.IsActive = false;
        user.SecurityStamp = Guid.NewGuid().ToString();

        (await _userManager.DeleteAsync(user)).EnsureSucceeded();
        _securityStampCache.InvalidateUser(user.Id);
        return true;
    }

    public async Task<IReadOnlyList<string>> GetRoleNamesAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await (
            from ur in _context.UserRoles
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.UserId == userId && r.Name != null
            select r.Name!)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountActiveUsersInRoleAsync(string roleName, CancellationToken cancellationToken = default)
    {
        var normalizedRoleName = roleName.Trim().ToUpperInvariant();
        return await (
            from u in _context.Users.AsNoTracking()
            join ur in _context.UserRoles on u.Id equals ur.UserId
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.IsActive && !u.IsDeleted && r.NormalizedName == normalizedRoleName
            select u.Id)
            .Distinct()
            .CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<int>> GetActiveUserIdsInRoleAsync(int roleId, CancellationToken cancellationToken = default)
    {
        return await (
            from u in _context.Users.AsNoTracking()
            join ur in _context.UserRoles on u.Id equals ur.UserId
            where u.IsActive && !u.IsDeleted && ur.RoleId == roleId
            select u.Id)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private IQueryable<UserDto> ProjectUsers(IQueryable<ApplicationUser> users)
    {
        return
            from u in users
            let primaryRole = (
                from ur in _context.UserRoles
                join r in _context.Roles on ur.RoleId equals r.Id
                where ur.UserId == u.Id
                orderby r.Id
                select new { r.Id, r.Name }).FirstOrDefault()
            select new UserDto
            {
                Id = u.Id,
                FirstName = u.FirstName,
                LastName = u.LastName,
                Email = u.Email ?? string.Empty,
                RoleId = primaryRole != null ? primaryRole.Id : 0,
                RoleName = primaryRole != null ? (primaryRole.Name ?? string.Empty) : string.Empty
            };
    }
}

namespace ERP.Infrastructure.Authentication;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Authentication;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Shared.Exceptions;
using ERP.Infrastructure.Identity;
using ERP.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using DomainPermissions = ERP.Domain.Identity.Permissions.Permissions;

public sealed class IdentityAuthService : IIdentityAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;
    private readonly IUserSecurityStampCache _securityStampCache;

    public IdentityAuthService(
        UserManager<ApplicationUser> userManager,
        AppDbContext context,
        IUserSecurityStampCache securityStampCache)
    {
        _userManager = userManager;
        _context = context;
        _securityStampCache = securityStampCache;
    }

    public async Task<int> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedLookup = (email ?? string.Empty).Trim();
        var user = await _userManager.FindByEmailAsync(normalizedLookup);

        if (user is null || !user.IsActive || user.IsDeleted)
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedException("Account is locked due to multiple failed login attempts. Please try again later.");
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedException("Invalid email or password.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        return user.Id;
    }

    public async Task<bool> IsActiveUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            return false;
        }

        return !await _userManager.IsLockedOutAsync(user);
    }

    public async Task<CurrentUserProfileDto?> GetCurrentUserProfileAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || !user.IsActive || user.IsDeleted
            || (user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow))
        {
            return null;
        }

        var roles = await (
            from ur in _context.UserRoles
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.UserId == user.Id
            orderby r.Id
            select r)
            .ToListAsync(cancellationToken);

        var roleNames = roles
            .Where(r => !string.IsNullOrWhiteSpace(r.Name))
            .Select(r => r.Name!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var isAdmin = roleNames.Any(r => r.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase));
        var effectivePermissions = isAdmin
            ? DomainPermissions.All.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList()
            : roles.SelectMany(r => r.GetPermissions())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();

        var fullName = $"{user.FirstName} {user.LastName}".Trim();

        return new CurrentUserProfileDto(
            user.Id,
            fullName,
            user.Email ?? string.Empty,
            user.IsActive,
            roleNames,
            effectivePermissions);
    }

    public async Task ChangePasswordAsync(
        int userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            throw new UnauthorizedException("User is not authenticated.");
        }

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        result.EnsureSucceeded("NewPassword");
        _securityStampCache.InvalidateUser(userId);
    }

    public async Task UpdateSecurityStampAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            throw new UnauthorizedException("User is not authenticated.");
        }

        (await _userManager.UpdateSecurityStampAsync(user)).EnsureSucceeded();
        _securityStampCache.InvalidateUser(userId);
    }

    public async Task<(int UserId, string Email, string ResetToken)?> GeneratePasswordResetTokenAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var normalizedLookup = (email ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedLookup))
        {
            return null;
        }

        var user = await _userManager.FindByEmailAsync(normalizedLookup);
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            return null;
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        return (user.Id, user.Email ?? normalizedLookup, token);
    }

    public async Task<int> ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var normalizedLookup = (email ?? string.Empty).Trim();
        var user = await _userManager.FindByEmailAsync(normalizedLookup);
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            throw new BusinessRuleValidationException("Invalid password reset request or token.");
        }

        var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
        result.EnsureSucceeded("NewPassword");
        _securityStampCache.InvalidateUser(user.Id);
        return user.Id;
    }
}

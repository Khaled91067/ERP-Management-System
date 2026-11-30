namespace ERP.Infrastructure.Authentication;

using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Authentication;
using ERP.Application.Common.Exceptions;
using ERP.Domain.Identity.Roles;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using DomainPermissions = ERP.Domain.Identity.Permissions.Permissions;

public sealed class TokenService : ITokenService
{
    private readonly JwtSettings _settings;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public TokenService(
        IOptions<JwtSettings> options,
        UserManager<ApplicationUser> userManager,
        AppDbContext context)
    {
        _settings = options.Value;
        _userManager = userManager;
        _context = context;
    }

    public async Task<string> GenerateTokenAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive || user.IsDeleted || await _userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedException("Invalid or inactive user.");
        }

        var roles = await (
            from ur in _context.UserRoles
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.UserId == user.Id
            select r)
            .ToListAsync(cancellationToken);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.GivenName, user.FirstName),
            new(JwtRegisteredClaimNames.FamilyName, user.LastName),
            new("security_stamp", user.SecurityStamp ?? string.Empty)
        };

        var uniquePermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var isAdministrator = false;

        foreach (var role in roles)
        {
            if (!string.IsNullOrWhiteSpace(role.Name))
            {
                claims.Add(new Claim(ClaimTypes.Role, role.Name));
                if (role.Name.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase))
                {
                    isAdministrator = true;
                }
            }

            foreach (var permission in role.GetPermissions())
            {
                uniquePermissions.Add(permission);
            }
        }

        if (isAdministrator)
        {
            foreach (var permission in DomainPermissions.All)
            {
                uniquePermissions.Add(permission);
            }
        }

        foreach (var permission in uniquePermissions)
        {
            claims.Add(new Claim("permission", permission));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_settings.ExpiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(randomBytes);
    }

    public string HashRefreshToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(hashBytes);
    }
}

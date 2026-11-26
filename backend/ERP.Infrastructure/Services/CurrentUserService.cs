namespace ERP.Infrastructure.Services;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;

using ERP.Application.Abstractions.Common;

using Microsoft.AspNetCore.Http;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? UserId => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? UserName => _httpContextAccessor.HttpContext?.User?.Identity?.Name
                            ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Email);

    public bool IsInRole(string role)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user is null)
            return false;

        return user.IsInRole(role) || user.HasClaim(ClaimTypes.Role, role);
    }

    public IReadOnlyCollection<string> Permissions
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user is null)
                return [];

            return user.Claims
                .Where(c => c.Type == "permission" && !string.IsNullOrWhiteSpace(c.Value))
                .Select(c => c.Value)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
    }
}

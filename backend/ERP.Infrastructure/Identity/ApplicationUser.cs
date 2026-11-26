namespace ERP.Infrastructure.Identity;

using System;
using System.Collections.Generic;

using ERP.Domain.Identity.Users;
using ERP.Domain.Shared.Abstractions;

using Microsoft.AspNetCore.Identity;

public class ApplicationUser : IdentityUser<int>, IAuditable, ISoftDeletable
{
    private readonly List<RefreshToken> _refreshTokens = [];

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? LastModifiedAt { get; set; }
    public string? LastModifiedBy { get; set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();
}

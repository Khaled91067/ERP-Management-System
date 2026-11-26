namespace ERP.Domain.Identity.Users;

using System;

using ERP.Domain.Shared.Base;
using ERP.Domain.Shared.Exceptions;

public class RefreshToken : BaseEntity
{
    public string TokenHash { get; private set; } = string.Empty;
    public Guid TokenFamilyId { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public int UserId { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsExpired => ExpiresAt <= DateTime.UtcNow;
    public bool IsRevoked => RevokedAt is not null;
    public bool IsActive => !IsExpired && !IsRevoked;

    private RefreshToken() { }

    public RefreshToken(string tokenHash, int userId, DateTime expiresAt, Guid? tokenFamilyId = null)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new BusinessRuleValidationException("Refresh token hash is required.");

        if (userId <= 0)
            throw new BusinessRuleValidationException("User ID must be valid.");

        if (tokenFamilyId == Guid.Empty)
            throw new BusinessRuleValidationException("Token family ID must be valid.");

        TokenHash = tokenHash.Trim();
        TokenFamilyId = tokenFamilyId ?? Guid.NewGuid();
        UserId = userId;
        CreatedAt = DateTime.UtcNow;
        ExpiresAt = expiresAt;
    }

    public void Revoke(string? replacedByTokenHash = null)
    {
        if (IsRevoked)
            throw new BusinessRuleValidationException("Refresh token is already revoked.");

        RevokedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(replacedByTokenHash))
        {
            ReplacedByTokenHash = replacedByTokenHash.Trim();
        }
    }
}

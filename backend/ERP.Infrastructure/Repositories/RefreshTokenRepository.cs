namespace ERP.Infrastructure.Repositories;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Domain.Identity.Users;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly AppDbContext _context;

    public RefreshTokenRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        return await _context.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);
    }

    public async Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken)
    {
        await _context.RefreshTokens.AddAsync(refreshToken, cancellationToken);
    }

    public async Task RevokeAllForUsersAsync(IEnumerable<int> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var activeTokens = await _context.RefreshTokens
            .Where(rt => ids.Contains(rt.UserId) && rt.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke();
        }
    }

    public async Task RevokeFamilyAsync(Guid tokenFamilyId, CancellationToken cancellationToken)
    {
        var activeTokens = await _context.RefreshTokens
            .Where(rt => rt.TokenFamilyId == tokenFamilyId && rt.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke();
        }
    }

    public async Task<int> DeleteExpiredOrOldRevokedAsync(
        DateTime utcNow,
        TimeSpan revokedRetention,
        CancellationToken cancellationToken = default)
    {
        var revokedCutoff = utcNow.Subtract(revokedRetention);
        var tokensToDelete = await _context.RefreshTokens
            .Where(rt => rt.ExpiresAt < utcNow || (rt.RevokedAt != null && rt.RevokedAt < revokedCutoff))
            .ToListAsync(cancellationToken);

        if (tokensToDelete.Count > 0)
        {
            _context.RefreshTokens.RemoveRange(tokensToDelete);
        }

        return tokensToDelete.Count;
    }
}

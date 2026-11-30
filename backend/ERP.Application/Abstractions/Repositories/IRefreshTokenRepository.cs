namespace ERP.Application.Abstractions.Repositories;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using ERP.Domain.Identity.Users;

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken);

    Task RevokeAllForUsersAsync(IEnumerable<int> userIds, CancellationToken cancellationToken);

    Task RevokeFamilyAsync(Guid tokenFamilyId, CancellationToken cancellationToken);

    Task<int> DeleteExpiredOrOldRevokedAsync(
        DateTime utcNow,
        TimeSpan revokedRetention,
        CancellationToken cancellationToken = default);
}

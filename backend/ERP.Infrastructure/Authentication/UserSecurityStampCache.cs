namespace ERP.Infrastructure.Authentication;

using ERP.Application.Abstractions.Authentication;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

public sealed class UserSecurityStampCache(
    IMemoryCache memoryCache,
    IServiceScopeFactory scopeFactory) : IUserSecurityStampCache
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    private sealed record CachedSecurityState(bool IsActive, string? SecurityStamp);

    public async Task<bool> IsValidAsync(
        int userId,
        string securityStamp,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(securityStamp))
        {
            return false;
        }

        var cacheKey = GetCacheKey(userId);
        if (!memoryCache.TryGetValue(cacheKey, out CachedSecurityState? state))
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new CachedSecurityState(u.IsActive, u.SecurityStamp))
                .FirstOrDefaultAsync(cancellationToken);

            state = user;
            if (state is not null)
            {
                memoryCache.Set(cacheKey, state, CacheTtl);
            }
        }

        return state is { IsActive: true }
            && string.Equals(state.SecurityStamp, securityStamp, StringComparison.Ordinal);
    }

    public void InvalidateUser(int userId) => memoryCache.Remove(GetCacheKey(userId));

    public void InvalidateUsers(IEnumerable<int> userIds)
    {
        foreach (var userId in userIds)
        {
            memoryCache.Remove(GetCacheKey(userId));
        }
    }

    private static string GetCacheKey(int userId) => $"auth:security-stamp:{userId}";
}

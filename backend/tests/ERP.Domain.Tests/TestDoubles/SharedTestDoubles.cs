namespace ERP.Domain.Tests.TestDoubles;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Communications;
using ERP.Domain.Identity.Users;
using ERP.Domain.Notifications;
using ERP.Domain.Shared.Base;

internal static class EntityTestHelper
{
    public static T WithId<T>(this T entity, int id) where T : BaseEntity
    {
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(entity, id);
        return entity;
    }
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.FromResult(1);
    }
}

internal sealed class FakeCacheService : ICacheService
{
    public List<string> RemovedKeys { get; } = [];
    public List<string> RemovedPrefixes { get; } = [];

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        RemovedKeys.Add(key);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        RemovedPrefixes.Add(prefix);
        return Task.CompletedTask;
    }

    public Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default)
        => factory(cancellationToken);
}

internal sealed class NullNotificationDispatcher : INotificationDispatcher
{
    public static readonly NullNotificationDispatcher Instance = new();

    public Task NotifyUserAsync(
        string userId,
        NotificationType type,
        string title,
        string message,
        string? actionRoute = null,
        string? referenceKey = null,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task NotifyUsersWithPermissionAsync(
        string permission,
        NotificationType type,
        string title,
        string message,
        string? actionRoute = null,
        string? referenceKey = null,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

internal sealed class FakeCurrentUserService : ICurrentUserService
{
    private readonly HashSet<string> _roles;

    public FakeCurrentUserService(
        string? userId,
        string? userName = "user@erpco.com",
        IEnumerable<string>? roles = null,
        params string[] permissions)
    {
        UserId = userId;
        UserName = userName;
        _roles = roles is not null
            ? new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Permissions = permissions;
    }

    public string? UserId { get; }
    public string? UserName { get; }
    public IReadOnlyCollection<string> Permissions { get; }

    public bool IsInRole(string role) => _roles.Contains(role);
}

internal sealed class InMemoryRefreshTokenRepository : IRefreshTokenRepository
{
    public List<RefreshToken> Tokens { get; } = [];
    public List<int> RevokedUserIds { get; } = [];

    public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
        => Task.FromResult(Tokens.FirstOrDefault(t => t.TokenHash == tokenHash));

    public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken)
    {
        Tokens.Add(refreshToken);
        return Task.CompletedTask;
    }

    public Task RevokeAllForUsersAsync(IEnumerable<int> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.ToList();
        RevokedUserIds.AddRange(ids);
        var idSet = ids.ToHashSet();
        foreach (var token in Tokens.Where(t => idSet.Contains(t.UserId) && t.RevokedAt == null))
        {
            token.Revoke();
        }
        return Task.CompletedTask;
    }

    public Task RevokeFamilyAsync(Guid tokenFamilyId, CancellationToken cancellationToken)
    {
        foreach (var token in Tokens.Where(t => t.TokenFamilyId == tokenFamilyId && t.RevokedAt == null))
        {
            token.Revoke();
        }
        return Task.CompletedTask;
    }

    public Task<int> DeleteExpiredOrOldRevokedAsync(
        DateTime utcNow,
        TimeSpan revokedRetention,
        CancellationToken cancellationToken = default)
    {
        var revokedCutoff = utcNow.Subtract(revokedRetention);
        var removed = Tokens.RemoveAll(rt =>
            rt.ExpiresAt < utcNow || (rt.RevokedAt != null && rt.RevokedAt < revokedCutoff));
        return Task.FromResult(removed);
    }
}

internal class InMemoryRepository<T> : IGenericRepository<T> where T : BaseEntity
{
    protected readonly List<T> Items = [];
    public List<T> DeletedItems { get; } = [];

    public InMemoryRepository(params T[] items)
    {
        foreach (var item in items)
        {
            Add(item);
        }
    }

    public IReadOnlyList<T> Entities => Items;

    public Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));

    public Task<T?> GetByIdNoTrackingAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<PagedResult<T>> GetPagedAsync(
        QueryOptions<T>? options = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new PagedResult<T>(
            Items.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Items.Count,
            page,
            pageSize));

    public void Add(T entity)
    {
        if (entity.Id == 0)
        {
            entity.WithId(Items.Count + 1);
        }
        Items.Add(entity);
    }

    public void Update(T entity) { }

    public void Delete(T entity)
    {
        DeletedItems.Add(entity);
        Items.Remove(entity);
    }

    public void SetOriginalRowVersion(T entity, byte[] rowVersion) { }
}

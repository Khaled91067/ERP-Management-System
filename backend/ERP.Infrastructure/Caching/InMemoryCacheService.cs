namespace ERP.Infrastructure.Caching;

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Caching;

using Microsoft.Extensions.Caching.Memory;

public sealed class InMemoryCacheService : ICacheService, IDisposable
{
    private const long MaxCacheEntries = 10_000;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions
    {
        SizeLimit = MaxCacheEntries
    });

    private readonly ConcurrentDictionary<string, byte> _keys = new(StringComparer.Ordinal);

    private Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(key, out var value) && value is T typed)
        {
            return Task.FromResult<T?>(typed);
        }

        return Task.FromResult(default(T));
    }

    private Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var entryOptions = new MemoryCacheEntryOptions
        {
            Size = 1
        };

        if (expiration.HasValue)
        {
            entryOptions.AbsoluteExpirationRelativeToNow = expiration.Value;
        }

        entryOptions.RegisterPostEvictionCallback((evictedKey, _, _, _) =>
        {
            if (evictedKey is string keyString)
            {
                _keys.TryRemove(keyString, out _);
            }
        });

        _cache.Set(key, value, entryOptions);
        _keys[key] = 0;

        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _cache.Remove(key);
        _keys.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefixKey, CancellationToken cancellationToken = default)
    {
        var matchingKeys = _keys.Keys
            .Where(k => k.StartsWith(prefixKey, StringComparison.Ordinal))
            .ToList();

        foreach (var key in matchingKeys)
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default)
    {
        var cachedResult = await GetAsync<T>(key, cancellationToken);
        if (cachedResult is not null)
        {
            return cachedResult;
        }

        var result = await factory(cancellationToken);

        if (result is not null)
        {
            await SetAsync(key, result, expiration, cancellationToken);
        }

        return result;
    }

    public void Dispose()
    {
        _cache.Dispose();
        _keys.Clear();
    }
}

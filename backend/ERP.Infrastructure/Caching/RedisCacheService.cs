namespace ERP.Infrastructure.Caching;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Caching;

using Microsoft.Extensions.Logging;

using StackExchange.Redis;

public sealed class RedisCacheService : ICacheService, IDisposable
{
    private readonly IConnectionMultiplexer _connectionMultiplexer;
    private readonly ILogger<RedisCacheService> _logger;
    private readonly JsonSerializerOptions _jsonSerializerOptions;

    public RedisCacheService(IConnectionMultiplexer connectionMultiplexer, ILogger<RedisCacheService> logger)
    {
        _connectionMultiplexer = connectionMultiplexer;
        _logger = logger;
        _jsonSerializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        _jsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    }

    private IDatabase Database => _connectionMultiplexer.GetDatabase();

    private async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var cachedValue = await Database.StringGetAsync(key);
            if (cachedValue.IsNullOrEmpty)
            {
                _logger.LogDebug("Cache miss for key: {CacheKey}", key);
                return default;
            }

            _logger.LogDebug("Cache hit for key: {CacheKey}", key);
            return JsonSerializer.Deserialize<T>(cachedValue.ToString(), _jsonSerializerOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache failed for key: {CacheKey}. Falling back to database.", key);
            return default;
        }
    }

    private async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var serializedValue = JsonSerializer.Serialize(value, _jsonSerializerOptions);
            await Database.StringSetAsync(key, serializedValue, expiration);
            _logger.LogDebug("Cache set for key: {CacheKey}", key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache failed to set key: {CacheKey}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await Database.KeyDeleteAsync(key);
            _logger.LogDebug("Cache removed for key: {CacheKey}", key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache failed to remove key: {CacheKey}", key);
        }
    }

    public async Task RemoveByPrefixAsync(string prefixKey, CancellationToken cancellationToken = default)
    {
        try
        {
            var endpoints = _connectionMultiplexer.GetEndPoints();
            if (endpoints.Length == 0) return;

            var server = _connectionMultiplexer.GetServer(endpoints.First());

            var keys = new List<RedisKey>();
            await foreach (var key in server.KeysAsync(pattern: $"{prefixKey}*", pageSize: 250).WithCancellation(cancellationToken))
            {
                keys.Add(key);
            }

            if (keys.Count > 0)
            {
                await Database.KeyDeleteAsync(keys.ToArray());
                _logger.LogDebug("Cache removed {Count} keys with prefix: {PrefixKey}", keys.Count, prefixKey);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache failed to remove keys by prefix: {PrefixKey}", prefixKey);
        }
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
        _connectionMultiplexer.Dispose();
    }
}

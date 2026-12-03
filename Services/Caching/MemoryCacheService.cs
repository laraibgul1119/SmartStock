using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace SmartStock.Services.Caching;

/// <summary>
/// In-process implementation of <see cref="ICacheService"/> backed by
/// <see cref="IMemoryCache"/>. The cache lives inside the web process, so it
/// removes the repeated dashboard/catalogue queries without any external
/// dependency. Each entry expires on an absolute timer and the whole cache is
/// flushed by <see cref="SmartStock.Data.CacheInvalidationInterceptor"/> after a successful
/// database save.
/// </summary>
public sealed class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly CacheSettings _settings;
    private readonly ILogger<MemoryCacheService> _logger;

    // One gate per key: if ten requests miss at the same time, only the first
    // runs the factory and the rest read the value it produced.
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.Ordinal);

    // Tracked so RemoveByPrefix can implement prefix invalidation, which
    // IMemoryCache does not provide out of the box.
    private readonly ConcurrentDictionary<string, byte> _keys = new(StringComparer.Ordinal);

    private long _hits;
    private long _misses;

    public MemoryCacheService(
        IMemoryCache cache,
        IOptions<CacheSettings> settings,
        ILogger<MemoryCacheService> logger)
    {
        _cache = cache;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? timeToLive = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(factory);

        if (!_settings.Enabled)
        {
            return await factory(cancellationToken);
        }

        if (TryRead<T>(key, out var cached))
        {
            Interlocked.Increment(ref _hits);
            return cached!;
        }

        var gate = _gates.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);

        try
        {
            // Double-check: another request may have filled the entry while we waited.
            if (TryRead<T>(key, out cached))
            {
                Interlocked.Increment(ref _hits);
                return cached!;
            }

            var value = await factory(cancellationToken);
            SetCore(key, value, timeToLive);
            Interlocked.Increment(ref _misses);

            _logger.LogDebug("In-memory cache filled {CacheKey}.", key);
            return value;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Set<T>(string key, T value, TimeSpan? timeToLive = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (!_settings.Enabled)
        {
            return;
        }

        SetCore(key, value, timeToLive);
    }

    public void Remove(string key)
    {
        _cache.Remove(key);
        _keys.TryRemove(key, out _);
    }

    public void RemoveByPrefix(string prefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);

        foreach (var key in _keys.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
        {
            Remove(key);
        }

        _logger.LogDebug("In-memory cache invalidated for prefix {CachePrefix}.", prefix);
    }

    public CacheStatistics GetStatistics() => new(
        _settings.Enabled,
        Interlocked.Read(ref _hits),
        Interlocked.Read(ref _misses),
        _keys.Count);

    private bool TryRead<T>(string key, out T? value)
    {
        return _cache.TryGetValue(key, out value);
    }

    private void SetCore<T>(string key, T value, TimeSpan? timeToLive)
    {
        if (value is null)
        {
            return;
        }

        var ttl = timeToLive ?? _settings.DefaultTtl;

        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl,
            Priority = CacheItemPriority.Normal
        };

        // Keep the tracked-key list in sync when an entry expires or is evicted.
        options.RegisterPostEvictionCallback(static (key, _, _, state) =>
        {
            if (key is string cacheKey && state is ConcurrentDictionary<string, byte> keys)
            {
                keys.TryRemove(cacheKey, out _);
            }
        }, _keys);

        _cache.Set(key, value, options);
        _keys[key] = 0;
    }
}

namespace SmartStock.Services.Caching;

/// <summary>
/// Small abstraction over <see cref="Microsoft.Extensions.Caching.Memory.IMemoryCache"/>.
/// Callers only deal with keys, factories and TTLs, which keeps controllers and
/// services free of cache plumbing and makes the cache easy to replace with a
/// distributed implementation later.
/// </summary>
public interface ICacheService
{
    /// <summary>
    /// Returns the cached value, or builds it with <paramref name="factory"/>
    /// and stores it. Concurrent misses for the same key are coalesced so the
    /// factory (and its database query) runs once.
    /// </summary>
    Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? timeToLive = null,
        CancellationToken cancellationToken = default);

    void Set<T>(string key, T value, TimeSpan? timeToLive = null);

    void Remove(string key);

    /// <summary>Removes every entry whose key starts with <paramref name="prefix"/>.</summary>
    void RemoveByPrefix(string prefix);

    CacheStatistics GetStatistics();
}

/// <summary>Snapshot of cache effectiveness, exposed by the admin cache endpoint.</summary>
public sealed record CacheStatistics(
    bool Enabled,
    long Hits,
    long Misses,
    int Entries)
{
    public long Requests => Hits + Misses;
    public double HitRate => Requests == 0 ? 0d : Math.Round((double)Hits / Requests, 3);
}

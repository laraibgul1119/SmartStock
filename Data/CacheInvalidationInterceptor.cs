using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartStock.Services.Caching;

namespace SmartStock.Data;

/// <summary>
/// Flushes the application cache after every successful database save. Writes
/// happen in product CRUD, purchases, checkout, category/supplier edits and
/// Identity user creation; hooking into EF Core keeps invalidation in one place
/// instead of scattering <c>cache.Remove</c> calls through every controller.
/// </summary>
public sealed class CacheInvalidationInterceptor : SaveChangesInterceptor
{
    private readonly ICacheService _cache;

    public CacheInvalidationInterceptor(ICacheService cache)
    {
        _cache = cache;
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        _cache.RemoveByPrefix(CacheKeys.Prefix);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        _cache.RemoveByPrefix(CacheKeys.Prefix);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}

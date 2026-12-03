using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartStock.Hubs;
using SmartStock.Models;
using SmartStock.Models.Repositories;
using SmartStock.Services.Caching;
using SmartStock.ViewModels;

namespace SmartStock.Services;

public sealed class StockNotificationService : IStockNotificationService
{
    private readonly IRepository<Product> _products;
    private readonly IHubContext<StockHub> _hub;
    private readonly ICacheService _cache;
    private readonly CacheSettings _cacheSettings;

    public StockNotificationService(
        IRepository<Product> products,
        IHubContext<StockHub> hub,
        ICacheService cache,
        IOptions<CacheSettings> cacheSettings)
    {
        _products = products;
        _hub = hub;
        _cache = cache;
        _cacheSettings = cacheSettings.Value;
    }

    public Task<StockAlertSummaryViewModel> GetSummaryAsync(
        int take = 5,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = CacheKeys.StockSummary(take);

        return _cache.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                var products = _products.Query().AsNoTracking();

                var lowStockCount = await products.CountAsync(
                    p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel, token);

                var outOfStockCount = await products.CountAsync(
                    p => p.StockQuantity <= 0, token);

                var items = await products
                    .Where(p => p.StockQuantity <= p.ReorderLevel)
                    .OrderBy(p => p.StockQuantity)
                    .ThenBy(p => p.Name)
                    .Take(take)
                    .Select(p => new StockAlertItem
                    {
                        Name = p.Name,
                        Sku = p.Sku,
                        CategoryName = p.Category.Name,
                        StockQuantity = p.StockQuantity,
                        ReorderLevel = p.ReorderLevel,
                        IsOutOfStock = p.StockQuantity <= 0
                    })
                    .ToListAsync(token);

                return new StockAlertSummaryViewModel
                {
                    LowStockCount = lowStockCount,
                    OutOfStockCount = outOfStockCount,
                    Items = items
                };
            },
            _cacheSettings.StockTtl,
            cancellationToken);
    }

    public async Task BroadcastAsync(CancellationToken cancellationToken = default)
    {
        // A save may have happened through another DbContext, so make sure the
        // snapshot we push is rebuilt rather than read from the cache.
        _cache.RemoveByPrefix(CacheKeys.StockSummaryPrefix);

        var summary = await GetSummaryAsync(cancellationToken: cancellationToken);
        await _hub.Clients.All.SendAsync("stockAlertsUpdated", summary, cancellationToken);
    }
}

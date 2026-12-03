using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartStock.Models;
using SmartStock.Services.Caching;

namespace SmartStock.Models.Repositories;

/// <summary>
/// Product-specific queries built on top of the generic repository.
/// The low-stock projection is cached because the admin dashboard, cashier
/// dashboard and inventory endpoint all ask for the same small list.
/// </summary>
public sealed class ProductRepository : IProductRepository
{
    private readonly IRepository<Product> _products;
    private readonly ICacheService _cache;
    private readonly CacheSettings _cacheSettings;

    public ProductRepository(
        IRepository<Product> products,
        ICacheService cache,
        IOptions<CacheSettings> cacheSettings)
    {
        _products = products;
        _cache = cache;
        _cacheSettings = cacheSettings.Value;
    }

    public Task<IReadOnlyList<LowStockProductDto>> GetLowStockAsync(
        CancellationToken cancellationToken = default)
    {
        return _cache.GetOrCreateAsync<IReadOnlyList<LowStockProductDto>>(
            CacheKeys.LowStock,
            async token => await _products.Query()
                .AsNoTracking()
                .Where(p => p.StockQuantity <= p.ReorderLevel)
                .OrderBy(p => p.StockQuantity)
                .ThenBy(p => p.Name)
                .Select(p => new LowStockProductDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Sku = p.Sku,
                    StockQuantity = p.StockQuantity,
                    ReorderLevel = p.ReorderLevel
                })
                .ToListAsync(token),
            _cacheSettings.StockTtl,
            cancellationToken);
    }
}

using Microsoft.EntityFrameworkCore;
using SmartStock.Models;

namespace SmartStock.Models.Repositories;

/// <summary>
/// Product-specific queries built on top of the generic repository.
/// </summary>
public sealed class ProductRepository : IProductRepository
{
    private readonly IRepository<Product> _products;

    public ProductRepository(IRepository<Product> products)
    {
        _products = products;
    }

    public async Task<IReadOnlyList<LowStockProductDto>> GetLowStockAsync(
        CancellationToken cancellationToken = default)
    {
        return await _products.Query()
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
            .ToListAsync(cancellationToken);
    }
}

using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SmartStock.Hubs;
using SmartStock.Models;
using SmartStock.Models.Repositories;
using SmartStock.ViewModels;

namespace SmartStock.Services;

public sealed class StockNotificationService : IStockNotificationService
{
    private readonly IRepository<Product> _products;
    private readonly IHubContext<StockHub> _hub;

    public StockNotificationService(IRepository<Product> products, IHubContext<StockHub> hub)
    {
        _products = products;
        _hub = hub;
    }

    public async Task<StockAlertSummaryViewModel> GetSummaryAsync(
        int take = 5,
        CancellationToken cancellationToken = default)
    {
        var products = _products.Query().AsNoTracking();

        var lowStockCount = await products.CountAsync(
            p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel, cancellationToken);

        var outOfStockCount = await products.CountAsync(
            p => p.StockQuantity <= 0, cancellationToken);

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
            .ToListAsync(cancellationToken);

        return new StockAlertSummaryViewModel
        {
            LowStockCount = lowStockCount,
            OutOfStockCount = outOfStockCount,
            Items = items
        };
    }

    public async Task BroadcastAsync(CancellationToken cancellationToken = default)
    {
        var summary = await GetSummaryAsync(cancellationToken: cancellationToken);
        await _hub.Clients.All.SendAsync("stockAlertsUpdated", summary, cancellationToken);
    }
}

namespace SmartStock.ViewModels;

/// <summary>
/// Snapshot pushed over SignalR and rendered by the stock-alert view component.
/// </summary>
public sealed class StockAlertSummaryViewModel
{
    public int LowStockCount { get; init; }
    public int OutOfStockCount { get; init; }
    public int TotalAlerts => LowStockCount + OutOfStockCount;
    public DateTime GeneratedAt { get; init; } = DateTime.Now;
    public List<StockAlertItem> Items { get; init; } = new();
}

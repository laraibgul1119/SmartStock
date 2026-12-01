using SmartStock.ViewModels;

namespace SmartStock.Services;

/// <summary>
/// Builds the stock-alert snapshot shown in the notification bell and pushes
/// it to every connected dashboard through SignalR.
/// </summary>
public interface IStockNotificationService
{
    Task<StockAlertSummaryViewModel> GetSummaryAsync(
        int take = 5,
        CancellationToken cancellationToken = default);

    Task BroadcastAsync(CancellationToken cancellationToken = default);
}

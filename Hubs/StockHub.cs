using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SmartStock.Services;
using SmartStock.ViewModels;

namespace SmartStock.Hubs;

/// <summary>
/// Live channel for stock alerts. Authenticated dashboards connect to
/// <c>/hubs/stock</c> and receive <c>stockAlertsUpdated</c> whenever stock changes.
/// </summary>
[Authorize]
public sealed class StockHub : Hub
{
    private readonly IStockNotificationService _stockNotifications;

    public StockHub(IStockNotificationService stockNotifications)
    {
        _stockNotifications = stockNotifications;
    }

    public override async Task OnConnectedAsync()
    {
        var summary = await _stockNotifications.GetSummaryAsync(5);
        await Clients.Caller.SendAsync("stockAlertsUpdated", summary);

        await base.OnConnectedAsync();
    }

    /// <summary>Lets a client request a fresh snapshot after reconnecting.</summary>
    public Task<StockAlertSummaryViewModel> GetSnapshot()
    {
        return _stockNotifications.GetSummaryAsync(5);
    }
}

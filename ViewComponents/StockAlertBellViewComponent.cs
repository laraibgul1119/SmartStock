using Microsoft.AspNetCore.Mvc;
using SmartStock.Services;

namespace SmartStock.ViewComponents;

/// <summary>
/// Renders the notification bell shown in the dashboard top bar.
/// The markup carries <c>data-stock-alert-*</c> hooks that
/// <c>stock-notifications.js</c> updates from the SignalR hub.
/// </summary>
public sealed class StockAlertBellViewComponent : ViewComponent
{
    private readonly IStockNotificationService _stockNotifications;

    public StockAlertBellViewComponent(IStockNotificationService stockNotifications)
    {
        _stockNotifications = stockNotifications;
    }

    public async Task<IViewComponentResult> InvokeAsync(int take = 5)
    {
        var summary = await _stockNotifications.GetSummaryAsync(take);
        return View(summary);
    }
}

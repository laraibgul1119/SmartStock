namespace SmartStock.Services.Caching;

/// <summary>
/// Single source of truth for cache keys. Every key starts with
/// <see cref="Prefix"/> so the whole application cache can be invalidated in
/// one operation after any database write.
/// </summary>
public static class CacheKeys
{
    public const string Prefix = "SmartStock:";

    public const string AdminDashboard = Prefix + "dashboard:admin";
    public const string CashierDashboard = Prefix + "dashboard:cashier";
    public const string HomeDashboard = Prefix + "dashboard:home";

    public const string LowStock = Prefix + "stock:low";
    public const string StockSummaryPrefix = Prefix + "stock:summary:";
    public static string StockSummary(int take) => $"{StockSummaryPrefix}{Math.Max(1, take)}";

    public const string CategoryOptions = Prefix + "options:categories";
    public const string SupplierOptions = Prefix + "options:suppliers";
    public const string ProductOptions = Prefix + "options:products";
}

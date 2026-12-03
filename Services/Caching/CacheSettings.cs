namespace SmartStock.Services.Caching;

/// <summary>
/// Tunable time-to-live values for the in-memory cache. Bound from the
/// <c>Caching</c> configuration section so behaviour can be adjusted per
/// environment (for example, shorter TTLs in production while stock is moving).
/// </summary>
public sealed class CacheSettings
{
    public const string SectionName = "Caching";

    /// <summary>Master switch. When false every call falls through to the database.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Fallback TTL for entries that do not specify one.</summary>
    public int DefaultTtlSeconds { get; set; } = 60;

    /// <summary>TTL for the owner/cashier dashboard aggregates.</summary>
    public int DashboardTtlSeconds { get; set; } = 30;

    /// <summary>TTL for the low-stock snapshot and dashboard notification bell.</summary>
    public int StockTtlSeconds { get; set; } = 15;

    /// <summary>TTL for slowly changing dropdown options (categories, suppliers, products).</summary>
    public int CatalogueTtlSeconds { get; set; } = 300;

    public TimeSpan DefaultTtl => TimeSpan.FromSeconds(Math.Max(1, DefaultTtlSeconds));
    public TimeSpan DashboardTtl => TimeSpan.FromSeconds(Math.Max(1, DashboardTtlSeconds));
    public TimeSpan StockTtl => TimeSpan.FromSeconds(Math.Max(1, StockTtlSeconds));
    public TimeSpan CatalogueTtl => TimeSpan.FromSeconds(Math.Max(1, CatalogueTtlSeconds));
}

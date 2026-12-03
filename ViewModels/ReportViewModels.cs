namespace SmartStock.ViewModels;

public sealed class ReportViewModel
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public string RangeLabel => $"{From:dd MMM yyyy} — {To:dd MMM yyyy}";

    public int SalesCount { get; set; }
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
    public decimal CostOfGoods { get; set; }
    public decimal GrossProfit { get; set; }
    public decimal Discounts { get; set; }
    public decimal Tax { get; set; }
    public decimal AverageSale { get; set; }

    public int PurchaseCount { get; set; }
    public int UnitsPurchased { get; set; }
    public decimal PurchaseSpend { get; set; }

    public List<ReportDayPoint> Daily { get; set; } = new();
    public List<ReportProductRow> TopProducts { get; set; } = new();
    public List<ReportCategoryRow> CategorySales { get; set; } = new();
    public List<ReportPaymentRow> Payments { get; set; } = new();
    public List<StockAlertItem> LowStock { get; set; } = new();
}

public sealed class ReportDayPoint
{
    public DateTime Date { get; set; }
    public decimal Revenue { get; set; }
    public decimal Profit { get; set; }
    public int SalesCount { get; set; }
}

public sealed class ReportProductRow
{
    public string Name { get; set; } = string.Empty;
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
    public decimal Profit { get; set; }
}

public sealed class ReportCategoryRow
{
    public string Name { get; set; } = string.Empty;
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
}

public sealed class ReportPaymentRow
{
    public string Method { get; set; } = string.Empty;
    public int SalesCount { get; set; }
    public decimal Revenue { get; set; }
}

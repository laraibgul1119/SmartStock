using Microsoft.AspNetCore.Mvc.Rendering;

namespace SmartStock.ViewModels;

public sealed class SalesListViewModel
{
    public string? Search { get; set; }
    public string? PaymentMethod { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    public PagedList<SaleListRow> Results { get; set; } = new();

    public int TotalSales { get; set; }
    public int TotalUnits { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal TotalProfit { get; set; }
    public decimal TotalDiscount { get; set; }
    public decimal TotalTax { get; set; }

    public IReadOnlyList<SelectListItem> PaymentMethods { get; set; } = Array.Empty<SelectListItem>();
}

public sealed class SaleListRow
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime SoldAt { get; set; }
    public string? CustomerName { get; set; }
    public string? CashierName { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public int LineCount { get; set; }
    public int UnitCount { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal Profit { get; set; }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SmartStock.ViewModels;

public sealed class PurchaseListViewModel
{
    public string? Search { get; set; }
    public int? SupplierId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = Array.Empty<SelectListItem>();
    public PagedList<PurchaseRow> Results { get; set; } = new();

    public int TotalPurchases { get; set; }
    public int TotalUnits { get; set; }
    public decimal TotalSpend { get; set; }
}

public sealed class PurchaseRow
{
    public int Id { get; set; }
    public string PurchaseNumber { get; set; } = string.Empty;
    public DateTime PurchasedAt { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public int LineCount { get; set; }
    public int UnitCount { get; set; }
    public decimal TotalAmount { get; set; }
    public string? RecordedByName { get; set; }
}

public sealed class PurchaseCreateViewModel
{
    [Required(ErrorMessage = "Choose a supplier.")]
    [Range(1, int.MaxValue, ErrorMessage = "Choose a supplier.")]
    [Display(Name = "Supplier")]
    public int? SupplierId { get; set; }

    [Required]
    [Display(Name = "Purchase date")]
    public DateTime PurchasedAt { get; set; } = DateTime.Now;

    [StringLength(300)]
    public string? Notes { get; set; }

    public List<PurchaseLineInput> Items { get; set; } = new() { new PurchaseLineInput() };

    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<ProductOption> Products { get; set; } = Array.Empty<ProductOption>();

    public decimal EstimatedTotal => Items.Sum(i => i.Quantity * i.UnitCost);
}

public sealed class PurchaseLineInput
{
    public int ProductId { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitCost { get; set; }
}

public sealed class ProductOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Unit { get; set; } = "pcs";
    public decimal CostPrice { get; set; }
    public int StockQuantity { get; set; }
    public int? SupplierId { get; set; }
}

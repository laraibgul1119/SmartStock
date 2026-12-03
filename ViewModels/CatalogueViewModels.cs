using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SmartStock.ViewModels;

// ---------------------------------------------------------------- products

public sealed class ProductListViewModel
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public string? Status { get; set; }

    public IReadOnlyList<SelectListItem> Categories { get; set; } = Array.Empty<SelectListItem>();
    public PagedList<ProductRow> Results { get; set; } = new();

    public int TotalProducts { get; set; }
    public int InStockCount { get; set; }
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public decimal StockValue { get; set; }
}

public sealed class ProductRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? SupplierName { get; set; }
    public decimal CostPrice { get; set; }
    public decimal SellingPrice { get; set; }
    public int StockQuantity { get; set; }
    public int ReorderLevel { get; set; }
    public string Unit { get; set; } = "pcs";

    public bool IsOutOfStock => StockQuantity <= 0;
    public bool IsLowStock => StockQuantity > 0 && StockQuantity <= ReorderLevel;
    public decimal StockValue => CostPrice * StockQuantity;
}

public sealed class ProductFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Product name")]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(40)]
    [Display(Name = "SKU / barcode")]
    public string Sku { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Choose a category.")]
    [Range(1, int.MaxValue, ErrorMessage = "Choose a category.")]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Display(Name = "Supplier")]
    public int? SupplierId { get; set; }

    [Range(0, 999999999, ErrorMessage = "Cost price cannot be negative.")]
    [Display(Name = "Cost price")]
    public decimal CostPrice { get; set; }

    [Range(0, 999999999, ErrorMessage = "Selling price cannot be negative.")]
    [Display(Name = "Selling price")]
    public decimal SellingPrice { get; set; }

    [Range(0, 1000000, ErrorMessage = "Stock cannot be negative.")]
    [Display(Name = "Stock on hand")]
    public int StockQuantity { get; set; }

    [Range(0, 1000000, ErrorMessage = "Reorder level cannot be negative.")]
    [Display(Name = "Reorder level")]
    public int ReorderLevel { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "Unit")]
    public string Unit { get; set; } = "pcs";

    public IReadOnlyList<SelectListItem> Categories { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = Array.Empty<SelectListItem>();

    public bool IsNew => Id == 0;

    public decimal MarginPercent => SellingPrice <= 0
        ? 0
        : ((SellingPrice - CostPrice) / SellingPrice) * 100;
}

// -------------------------------------------------------------- categories

public sealed class CategoryListViewModel
{
    public PagedList<CategoryRow> Results { get; set; } = new();
    public int TotalCategories { get; set; }
    public int TotalProducts { get; set; }
}

public sealed class CategoryRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int ProductCount { get; set; }
    public int UnitsInStock { get; set; }
}

public sealed class CategoryFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    public int ProductCount { get; set; }
    public bool IsNew => Id == 0;
}

// --------------------------------------------------------------- suppliers

public sealed class SupplierListViewModel
{
    public string? Search { get; set; }
    public PagedList<SupplierRow> Results { get; set; } = new();
    public int TotalSuppliers { get; set; }
    public int ProductsSupplied { get; set; }
}

public sealed class SupplierRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public int ProductCount { get; set; }
}

public sealed class SupplierFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Contact person")]
    public string? ContactPerson { get; set; }

    [StringLength(30)]
    [Phone]
    public string? Phone { get; set; }

    [StringLength(120), EmailAddress]
    public string? Email { get; set; }

    public int ProductCount { get; set; }
    public bool IsNew => Id == 0;
}

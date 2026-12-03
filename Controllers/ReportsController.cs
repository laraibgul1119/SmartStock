using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.ViewModels;

namespace SmartStock.Controllers
{
    /// <summary>Business performance reports and CSV exports for the shop owner.</summary>
    [Authorize(Roles = RoleNames.Admin)]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public ReportsController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(DateTime? from, DateTime? to)
        {
            var (start, endInclusive, endExclusive) = NormalizeRange(from, to);

            var sales = _db.Sales.AsNoTracking()
                .Where(s => s.SoldAt >= start && s.SoldAt < endExclusive);

            var items = _db.SaleItems.AsNoTracking()
                .Where(i => i.Sale.SoldAt >= start && i.Sale.SoldAt < endExclusive);

            var purchases = _db.Purchases.AsNoTracking()
                .Where(p => p.PurchasedAt >= start && p.PurchasedAt < endExclusive);

            var revenue = await sales.Select(s => (decimal?)s.TotalAmount).SumAsync() ?? 0m;
            var salesCount = await sales.CountAsync();
            var discounts = await sales.Select(s => (decimal?)s.DiscountAmount).SumAsync() ?? 0m;
            var tax = await sales.Select(s => (decimal?)s.TaxAmount).SumAsync() ?? 0m;

            var unitsSold = await items.SumAsync(i => (int?)i.Quantity) ?? 0;
            var costOfGoods = await items
                .Select(i => (decimal?)(i.Quantity * i.UnitCost))
                .SumAsync() ?? 0m;
            var grossProfit = await items
                .Select(i => (decimal?)((i.Quantity * i.UnitPrice) - (i.Quantity * i.UnitCost)))
                .SumAsync() ?? 0m;

            var vm = new ReportViewModel
            {
                From = start,
                To = endInclusive,
                SalesCount = salesCount,
                UnitsSold = unitsSold,
                Revenue = revenue,
                CostOfGoods = costOfGoods,
                GrossProfit = grossProfit,
                Discounts = discounts,
                Tax = tax,
                AverageSale = salesCount == 0 ? 0m : Math.Round(revenue / salesCount, 2),
                PurchaseCount = await purchases.CountAsync(),
                UnitsPurchased = await purchases.SelectMany(p => p.Items).SumAsync(i => (int?)i.Quantity) ?? 0,
                PurchaseSpend = await purchases.Select(p => (decimal?)p.TotalAmount).SumAsync() ?? 0m,

                TopProducts = await items
                    .GroupBy(i => i.ProductName)
                    .Select(g => new ReportProductRow
                    {
                        Name = g.Key,
                        UnitsSold = g.Sum(i => i.Quantity),
                        Revenue = g.Sum(i => i.Quantity * i.UnitPrice),
                        Profit = g.Sum(i => (i.Quantity * i.UnitPrice) - (i.Quantity * i.UnitCost))
                    })
                    .OrderByDescending(p => p.Revenue)
                    .Take(8)
                    .ToListAsync(),

                CategorySales = await items
                    .GroupBy(i => i.Product.Category.Name)
                    .Select(g => new ReportCategoryRow
                    {
                        Name = g.Key,
                        UnitsSold = g.Sum(i => i.Quantity),
                        Revenue = g.Sum(i => i.Quantity * i.UnitPrice)
                    })
                    .OrderByDescending(c => c.Revenue)
                    .ToListAsync(),

                Payments = await sales
                    .GroupBy(s => s.PaymentMethod)
                    .Select(g => new ReportPaymentRow
                    {
                        Method = g.Key,
                        SalesCount = g.Count(),
                        Revenue = g.Sum(s => s.TotalAmount)
                    })
                    .OrderByDescending(p => p.Revenue)
                    .ToListAsync(),

                LowStock = await _db.Products.AsNoTracking()
                    .Where(p => p.StockQuantity <= p.ReorderLevel)
                    .OrderBy(p => p.StockQuantity)
                    .ThenBy(p => p.Name)
                    .Select(p => new StockAlertItem
                    {
                        Name = p.Name,
                        Sku = p.Sku,
                        CategoryName = p.Category.Name,
                        StockQuantity = p.StockQuantity,
                        ReorderLevel = p.ReorderLevel,
                        IsOutOfStock = p.StockQuantity <= 0
                    })
                    .Take(10)
                    .ToListAsync()
            };

            // Daily series, merged so the chart has one bucket for every day in the range.
            var revenueByDay = await sales
                .GroupBy(s => s.SoldAt.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Revenue = g.Sum(s => s.TotalAmount),
                    SalesCount = g.Count()
                })
                .ToListAsync();

            var profitByDay = await items
                .GroupBy(i => i.Sale.SoldAt.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Profit = g.Sum(i => (i.Quantity * i.UnitPrice) - (i.Quantity * i.UnitCost))
                })
                .ToListAsync();

            var revenueLookup = revenueByDay.ToDictionary(d => d.Date);
            var profitLookup = profitByDay.ToDictionary(d => d.Date);

            for (var day = start; day <= endInclusive; day = day.AddDays(1))
            {
                revenueLookup.TryGetValue(day, out var revenuePoint);
                profitLookup.TryGetValue(day, out var profitPoint);

                vm.Daily.Add(new ReportDayPoint
                {
                    Date = day,
                    Revenue = revenuePoint?.Revenue ?? 0m,
                    SalesCount = revenuePoint?.SalesCount ?? 0,
                    Profit = profitPoint?.Profit ?? 0m
                });
            }

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> ExportSalesCsv(DateTime? from, DateTime? to)
        {
            var (start, endInclusive, endExclusive) = NormalizeRange(from, to);

            var rows = await _db.Sales.AsNoTracking()
                .Where(s => s.SoldAt >= start && s.SoldAt < endExclusive)
                .OrderBy(s => s.SoldAt)
                .Select(s => new
                {
                    s.InvoiceNumber,
                    s.SoldAt,
                    s.CustomerName,
                    s.CashierName,
                    s.PaymentMethod,
                    ItemCount = s.Items.Sum(i => (int?)i.Quantity) ?? 0,
                    s.Subtotal,
                    s.DiscountAmount,
                    s.TaxAmount,
                    s.TotalAmount,
                    Profit = s.Items.Sum(i => (decimal?)((i.Quantity * i.UnitPrice) - (i.Quantity * i.UnitCost))) ?? 0m
                })
                .ToListAsync();

            var csv = new StringBuilder();
            csv.AppendLine("Invoice,Date,Customer,Cashier,Payment,Units,Subtotal,Discount,Tax,Total,Profit");
            foreach (var row in rows)
            {
                csv.AppendLine(string.Join(',',
                    Csv(row.InvoiceNumber),
                    Csv(row.SoldAt.ToString("yyyy-MM-dd HH:mm")),
                    Csv(row.CustomerName ?? "Walk-in"),
                    Csv(row.CashierName ?? ""),
                    Csv(row.PaymentMethod),
                    row.ItemCount,
                    row.Subtotal.ToString("0.00"),
                    row.DiscountAmount.ToString("0.00"),
                    row.TaxAmount.ToString("0.00"),
                    row.TotalAmount.ToString("0.00"),
                    row.Profit.ToString("0.00")));
            }

            return CsvFile(csv, $"smartstock-sales-{start:yyyyMMdd}-{endInclusive:yyyyMMdd}.csv");
        }

        [HttpGet]
        public async Task<IActionResult> ExportPurchasesCsv(DateTime? from, DateTime? to)
        {
            var (start, endInclusive, endExclusive) = NormalizeRange(from, to);

            var rows = await _db.Purchases.AsNoTracking()
                .Where(p => p.PurchasedAt >= start && p.PurchasedAt < endExclusive)
                .OrderBy(p => p.PurchasedAt)
                .Select(p => new
                {
                    p.PurchaseNumber,
                    p.PurchasedAt,
                    p.SupplierName,
                    p.RecordedByName,
                    Units = p.Items.Sum(i => (int?)i.Quantity) ?? 0,
                    p.TotalAmount
                })
                .ToListAsync();

            var csv = new StringBuilder();
            csv.AppendLine("Purchase,Date,Supplier,Recorded by,Units,Total");
            foreach (var row in rows)
            {
                csv.AppendLine(string.Join(',',
                    Csv(row.PurchaseNumber),
                    Csv(row.PurchasedAt.ToString("yyyy-MM-dd HH:mm")),
                    Csv(row.SupplierName),
                    Csv(row.RecordedByName ?? ""),
                    row.Units,
                    row.TotalAmount.ToString("0.00")));
            }

            return CsvFile(csv, $"smartstock-purchases-{start:yyyyMMdd}-{endInclusive:yyyyMMdd}.csv");
        }

        [HttpGet]
        public async Task<IActionResult> ExportInventoryCsv()
        {
            var rows = await _db.Products.AsNoTracking()
                .OrderBy(p => p.Category.Name)
                .ThenBy(p => p.Name)
                .Select(p => new
                {
                    p.Sku,
                    p.Name,
                    Category = p.Category.Name,
                    Supplier = p.Supplier != null ? p.Supplier.Name : "",
                    p.StockQuantity,
                    p.ReorderLevel,
                    p.Unit,
                    p.CostPrice,
                    p.SellingPrice,
                    StockValue = p.CostPrice * p.StockQuantity
                })
                .ToListAsync();

            var csv = new StringBuilder();
            csv.AppendLine("SKU,Product,Category,Supplier,Stock,Reorder level,Unit,Cost price,Selling price,Stock value");
            foreach (var row in rows)
            {
                csv.AppendLine(string.Join(',',
                    Csv(row.Sku),
                    Csv(row.Name),
                    Csv(row.Category),
                    Csv(row.Supplier),
                    row.StockQuantity,
                    row.ReorderLevel,
                    Csv(row.Unit),
                    row.CostPrice.ToString("0.00"),
                    row.SellingPrice.ToString("0.00"),
                    row.StockValue.ToString("0.00")));
            }

            return CsvFile(csv, $"smartstock-inventory-{DateTime.Today:yyyyMMdd}.csv");
        }

        private static (DateTime start, DateTime endInclusive, DateTime endExclusive) NormalizeRange(
            DateTime? from, DateTime? to)
        {
            var endInclusive = (to ?? DateTime.Today).Date;
            var start = (from ?? endInclusive.AddDays(-29)).Date;

            if (start > endInclusive)
            {
                (start, endInclusive) = (endInclusive, start);
            }

            return (start, endInclusive, endInclusive.AddDays(1));
        }

        private static FileContentResult CsvFile(StringBuilder csv, string fileName)
        {
            var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            return new FileContentResult(encoding.GetBytes(csv.ToString()), "text/csv")
            {
                FileDownloadName = fileName
            };
        }

        private static string Csv(string? value)
        {
            value ??= string.Empty;
            return value.Contains(',') || value.Contains('"') || value.Contains('\n')
                ? $"\"{value.Replace("\"", "\"\"")}\""
                : value;
        }
    }
}

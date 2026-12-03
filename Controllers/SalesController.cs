using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.ViewModels;

namespace SmartStock.Controllers
{
    /// <summary>Shop-owner sales ledger and invoice viewer.</summary>
    [Authorize(Roles = RoleNames.Admin)]
    public class SalesController : Controller
    {
        private const int PageSize = 15;

        private readonly ApplicationDbContext _db;

        public SalesController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search, string? paymentMethod, DateTime? from, DateTime? to, int page = 1)
        {
            page = Math.Max(1, page);

            var query = _db.Sales.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(s =>
                    s.InvoiceNumber.Contains(term) ||
                    (s.CustomerName != null && s.CustomerName.Contains(term)) ||
                    (s.CashierName != null && s.CashierName.Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(paymentMethod))
            {
                query = query.Where(s => s.PaymentMethod == paymentMethod);
            }

            if (from.HasValue)
            {
                var start = from.Value.Date;
                query = query.Where(s => s.SoldAt >= start);
            }

            if (to.HasValue)
            {
                var end = to.Value.Date.AddDays(1);
                query = query.Where(s => s.SoldAt < end);
            }

            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Min(page, totalPages);

            var rows = await query
                .OrderByDescending(s => s.SoldAt)
                .ThenByDescending(s => s.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(s => new SaleListRow
                {
                    Id = s.Id,
                    InvoiceNumber = s.InvoiceNumber,
                    SoldAt = s.SoldAt,
                    CustomerName = s.CustomerName,
                    CashierName = s.CashierName,
                    PaymentMethod = s.PaymentMethod,
                    LineCount = s.Items.Count,
                    UnitCount = s.Items.Sum(i => (int?)i.Quantity) ?? 0,
                    Subtotal = s.Subtotal,
                    DiscountAmount = s.DiscountAmount,
                    TaxAmount = s.TaxAmount,
                    TotalAmount = s.TotalAmount,
                    Profit = s.Items.Sum(i => (decimal?)((i.Quantity * i.UnitPrice) - (i.Quantity * i.UnitCost))) ?? 0m
                })
                .ToListAsync();

            var vm = new SalesListViewModel
            {
                Search = search,
                PaymentMethod = paymentMethod,
                From = from,
                To = to,
                PaymentMethods = PaymentMethodOptions(),
                Results = new PagedList<SaleListRow>
                {
                    Items = rows,
                    Page = page,
                    PageSize = PageSize,
                    TotalCount = total
                },
                TotalSales = total,
                TotalUnits = await query.SelectMany(s => s.Items).SumAsync(i => (int?)i.Quantity) ?? 0,
                TotalRevenue = await query.Select(s => (decimal?)s.TotalAmount).SumAsync() ?? 0m,
                TotalDiscount = await query.Select(s => (decimal?)s.DiscountAmount).SumAsync() ?? 0m,
                TotalTax = await query.Select(s => (decimal?)s.TaxAmount).SumAsync() ?? 0m,
                TotalProfit = await query
                    .SelectMany(s => s.Items)
                    .SumAsync(i => (decimal?)((i.Quantity * i.UnitPrice) - (i.Quantity * i.UnitCost))) ?? 0m
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Invoice(int id)
        {
            var sale = await _db.Sales.AsNoTracking()
                .Include(s => s.Items)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale is null)
            {
                return NotFound();
            }

            return View(sale);
        }

        private static IReadOnlyList<SelectListItem> PaymentMethodOptions() => new List<SelectListItem>
        {
            new("Cash", "Cash"),
            new("Card", "Card")
        };
    }
}

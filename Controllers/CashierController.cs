using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.Models.Repositories;
using SmartStock.Services;
using SmartStock.Services.Caching;
using SmartStock.ViewModels;

namespace SmartStock.Controllers
{
    /// <summary>Cashier dashboard: today's counter activity, product lookup and quick sale.</summary>
    [Authorize(Roles = RoleNames.Cashier)]
    public class CashierController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IRepository<Product> _products;
        private readonly IRepository<Sale> _sales;
        private readonly ICartService _cart;
        private readonly IStockNotificationService _stockNotifications;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICacheService _cache;
        private readonly CacheSettings _cacheSettings;

        public CashierController(
            ApplicationDbContext db,
            IRepository<Product> products,
            IRepository<Sale> sales,
            ICartService cart,
            IStockNotificationService stockNotifications,
            UserManager<ApplicationUser> userManager,
            ICacheService cache,
            IOptions<CacheSettings> cacheSettings)
        {
            _db = db;
            _products = products;
            _sales = sales;
            _cart = cart;
            _stockNotifications = stockNotifications;
            _userManager = userManager;
            _cache = cache;
            _cacheSettings = cacheSettings.Value;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var vm = await _cache.GetOrCreateAsync(
                CacheKeys.CashierDashboard,
                BuildDashboardAsync,
                _cacheSettings.DashboardTtl,
                HttpContext.RequestAborted);

            return View(vm);
        }

        private async Task<CashierDashboardViewModel> BuildDashboardAsync(CancellationToken cancellationToken)
        {
            var today = DateTime.Today;

            return new CashierDashboardViewModel
            {
                SalesToday = await _db.Sales.AsNoTracking().CountAsync(
                    s => s.SoldAt >= today, cancellationToken),
                RevenueToday = await _db.Sales.AsNoTracking()
                    .Where(s => s.SoldAt >= today)
                    .SumAsync(s => s.TotalAmount, cancellationToken),

                LowStockCount = await _db.Products.AsNoTracking()
                    .CountAsync(p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel, cancellationToken),
                OutOfStockCount = await _db.Products.AsNoTracking()
                    .CountAsync(p => p.StockQuantity <= 0, cancellationToken),

                Products = await _db.Products.AsNoTracking()
                    .OrderBy(p => p.Name)
                    .Select(p => new ProductLookupItem
                    {
                        Id = p.Id,
                        Name = p.Name,
                        Sku = p.Sku,
                        CategoryName = p.Category.Name,
                        SellingPrice = p.SellingPrice,
                        StockQuantity = p.StockQuantity,
                        ReorderLevel = p.ReorderLevel
                    })
                    .ToListAsync(cancellationToken),

                RecentSales = await _db.Sales.AsNoTracking()
                    .OrderByDescending(s => s.SoldAt)
                    .Take(8)
                    .Select(s => new SaleRow
                    {
                        InvoiceNumber = s.InvoiceNumber,
                        SoldAt = s.SoldAt,
                        ItemCount = s.Items.Count,
                        TotalAmount = s.TotalAmount,
                        PaymentMethod = s.PaymentMethod,
                        CashierName = s.CashierName
                    })
                    .ToListAsync(cancellationToken)
            };
        }

        // ----------------------------------------------------------- session cart

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
        {
            var product = await _products.GetByIdAsync(productId);

            if (product is null)
            {
                return NotFound();
            }

            if (product.StockQuantity <= 0)
            {
                return BadRequest("This product is out of stock.");
            }

            _cart.Add(new CartItem
            {
                ProductId = product.Id,
                Name = product.Name,
                Sku = product.Sku,
                UnitPrice = product.SellingPrice,
                AvailableStock = product.StockQuantity
            }, quantity);

            return ViewComponent("CartSummary");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateCart(int productId, int quantity)
        {
            _cart.SetQuantity(productId, quantity);
            return ViewComponent("CartSummary");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveFromCart(int productId)
        {
            _cart.Remove(productId);
            return ViewComponent("CartSummary");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ClearCart()
        {
            _cart.Clear();
            return ViewComponent("CartSummary");
        }

        // ------------------------------------------------------------- checkout

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(
            string? customerName,
            string? customerPhone,
            string paymentMethod = "Cash",
            decimal discount = 0,
            decimal taxPercent = 0,
            decimal? amountTendered = null)
        {
            var items = _cart.Items;

            if (items.Count == 0)
            {
                TempData["CartError"] = "Your cart is empty. Add a product before completing a sale.";
                return RedirectToAction(nameof(Index));
            }

            if (paymentMethod is not ("Cash" or "Card"))
            {
                paymentMethod = "Cash";
            }

            var productIds = items.Select(i => i.ProductId).ToList();
            var products = await _products.Query()
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var item in items)
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                {
                    TempData["CartError"] = $"'{item.Name}' is no longer on file. Please remove it and try again.";
                    return RedirectToAction(nameof(Index));
                }

                if (product.StockQuantity < item.Quantity)
                {
                    TempData["CartError"] =
                        $"'{product.Name}' only has {product.StockQuantity} left in stock. Reduce the quantity and try again.";
                    return RedirectToAction(nameof(Index));
                }
            }

            var subtotal = items.Sum(i => i.LineTotal);
            discount = Math.Round(Math.Clamp(discount, 0m, subtotal), 2);
            taxPercent = Math.Round(Math.Clamp(taxPercent, 0m, 100m), 2);

            var taxable = subtotal - discount;
            var tax = Math.Round(taxable * taxPercent / 100m, 2);
            var total = Math.Round(taxable + tax, 2);

            var tendered = paymentMethod == "Card"
                ? total
                : (amountTendered.HasValue ? Math.Round(amountTendered.Value, 2) : total);

            if (paymentMethod == "Cash" && tendered < total)
            {
                TempData["CartError"] = $"The amount received ({tendered:N2}) is less than the total ({total:N2}).";
                return RedirectToAction(nameof(Index));
            }

            var cashier = await _userManager.GetUserAsync(User);

            var sale = new Sale
            {
                InvoiceNumber = $"INV-{DateTime.Now:yyyyMMdd-HHmmssfff}",
                SoldAt = DateTime.Now,
                Subtotal = subtotal,
                DiscountAmount = discount,
                TaxAmount = tax,
                TotalAmount = total,
                AmountTendered = tendered,
                PaymentMethod = paymentMethod,
                CustomerName = string.IsNullOrWhiteSpace(customerName) ? null : customerName.Trim(),
                CustomerPhone = string.IsNullOrWhiteSpace(customerPhone) ? null : customerPhone.Trim(),
                CashierId = cashier?.Id,
                CashierName = cashier?.FullName
            };

            foreach (var item in items)
            {
                var product = products[item.ProductId];

                sale.Items.Add(new SaleItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Quantity = item.Quantity,
                    UnitPrice = product.SellingPrice,
                    UnitCost = product.CostPrice
                });

                // Stock leaves the shelf at the moment the sale is recorded.
                product.StockQuantity -= item.Quantity;
            }

            await _sales.AddAsync(sale);
            await _sales.SaveChangesAsync();

            _cart.Clear();

            // Push the new stock levels to every open dashboard.
            await _stockNotifications.BroadcastAsync();

            return RedirectToAction(nameof(Receipt), new { id = sale.Id });
        }

        // --------------------------------------------------------- sales history

        [HttpGet]
        public async Task<IActionResult> Sales(
            string? search, string? paymentMethod, DateTime? from, DateTime? to, int page = 1)
        {
            const int pageSize = 15;
            page = Math.Max(1, page);

            var query = _db.Sales.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(s =>
                    s.InvoiceNumber.Contains(term) ||
                    (s.CustomerName != null && s.CustomerName.Contains(term)));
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
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Min(page, totalPages);

            var rows = await query
                .OrderByDescending(s => s.SoldAt)
                .ThenByDescending(s => s.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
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
                PaymentMethods = new List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>
                {
                    new("Cash", "Cash"),
                    new("Card", "Card")
                },
                Results = new PagedList<SaleListRow>
                {
                    Items = rows,
                    Page = page,
                    PageSize = pageSize,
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
        public async Task<IActionResult> Receipt(int id)
        {
            var sale = await _sales.Query()
                .AsNoTracking()
                .Include(s => s.Items)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale is null)
            {
                return NotFound();
            }

            return View(sale);
        }
    }
}

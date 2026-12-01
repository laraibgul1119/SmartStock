using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.Models.Repositories;
using SmartStock.Services;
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

        public CashierController(
            ApplicationDbContext db,
            IRepository<Product> products,
            IRepository<Sale> sales,
            ICartService cart,
            IStockNotificationService stockNotifications,
            UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _products = products;
            _sales = sales;
            _cart = cart;
            _stockNotifications = stockNotifications;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var today = DateTime.Today;

            var vm = new CashierDashboardViewModel
            {
                SalesToday = await _db.Sales.AsNoTracking().CountAsync(s => s.SoldAt >= today),
                RevenueToday = await _db.Sales.AsNoTracking()
                    .Where(s => s.SoldAt >= today)
                    .SumAsync(s => s.TotalAmount),

                LowStockCount = await _db.Products.AsNoTracking()
                    .CountAsync(p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel),
                OutOfStockCount = await _db.Products.AsNoTracking()
                    .CountAsync(p => p.StockQuantity <= 0),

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
                    .ToListAsync(),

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
                    .ToListAsync()
            };

            return View(vm);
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
        public async Task<IActionResult> Checkout(string? customerName, string paymentMethod = "Cash")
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

            var cashier = await _userManager.GetUserAsync(User);

            var sale = new Sale
            {
                InvoiceNumber = $"INV-{DateTime.Now:yyyyMMdd-HHmmssfff}",
                SoldAt = DateTime.Now,
                PaymentMethod = paymentMethod,
                CustomerName = string.IsNullOrWhiteSpace(customerName) ? null : customerName.Trim(),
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
                    UnitPrice = product.SellingPrice
                });

                // Stock leaves the shelf at the moment the sale is recorded.
                product.StockQuantity -= item.Quantity;
            }

            sale.TotalAmount = sale.Items.Sum(i => i.LineTotal);

            await _sales.AddAsync(sale);
            await _sales.SaveChangesAsync();

            _cart.Clear();

            // Push the new stock levels to every open dashboard.
            await _stockNotifications.BroadcastAsync();

            return RedirectToAction(nameof(Receipt), new { id = sale.Id });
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

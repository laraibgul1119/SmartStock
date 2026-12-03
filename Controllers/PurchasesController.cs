using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.Services;
using SmartStock.Services.Caching;
using SmartStock.ViewModels;

namespace SmartStock.Controllers
{
    /// <summary>
    /// Shop-owner purchase recording. Every saved purchase raises the stock
    /// level of the products received and updates their latest cost price.
    /// </summary>
    [Authorize(Roles = RoleNames.Admin)]
    public class PurchasesController : Controller
    {
        private const int PageSize = 15;

        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IStockNotificationService _stockNotifications;
        private readonly ICacheService _cache;
        private readonly CacheSettings _cacheSettings;

        public PurchasesController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            IStockNotificationService stockNotifications,
            ICacheService cache,
            IOptions<CacheSettings> cacheSettings)
        {
            _db = db;
            _userManager = userManager;
            _stockNotifications = stockNotifications;
            _cache = cache;
            _cacheSettings = cacheSettings.Value;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search, int? supplierId, DateTime? from, DateTime? to, int page = 1)
        {
            page = Math.Max(1, page);

            var query = _db.Purchases.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(p =>
                    p.PurchaseNumber.Contains(term) ||
                    p.SupplierName.Contains(term) ||
                    (p.Notes != null && p.Notes.Contains(term)));
            }

            if (supplierId is > 0)
            {
                query = query.Where(p => p.SupplierId == supplierId.Value);
            }

            if (from.HasValue)
            {
                var start = from.Value.Date;
                query = query.Where(p => p.PurchasedAt >= start);
            }

            if (to.HasValue)
            {
                var end = to.Value.Date.AddDays(1);
                query = query.Where(p => p.PurchasedAt < end);
            }

            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Min(page, totalPages);

            var rows = await query
                .OrderByDescending(p => p.PurchasedAt)
                .ThenByDescending(p => p.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(p => new PurchaseRow
                {
                    Id = p.Id,
                    PurchaseNumber = p.PurchaseNumber,
                    PurchasedAt = p.PurchasedAt,
                    SupplierName = p.SupplierName,
                    LineCount = p.Items.Count,
                    UnitCount = p.Items.Sum(i => (int?)i.Quantity) ?? 0,
                    TotalAmount = p.TotalAmount,
                    RecordedByName = p.RecordedByName
                })
                .ToListAsync();

            var vm = new PurchaseListViewModel
            {
                Search = search,
                SupplierId = supplierId,
                From = from,
                To = to,
                Suppliers = await SupplierOptionsAsync(),
                Results = new PagedList<PurchaseRow>
                {
                    Items = rows,
                    Page = page,
                    PageSize = PageSize,
                    TotalCount = total
                },
                TotalPurchases = total,
                TotalUnits = await query.SelectMany(p => p.Items).SumAsync(i => (int?)i.Quantity) ?? 0,
                TotalSpend = await query.Select(p => (decimal?)p.TotalAmount).SumAsync() ?? 0m
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var vm = new PurchaseCreateViewModel();
            await PopulateOptionsAsync(vm);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PurchaseCreateViewModel model)
        {
            // Empty rows added by the browser are ignored rather than treated as errors.
            model.Items = (model.Items ?? new List<PurchaseLineInput>())
                .Where(i => i.ProductId > 0 || i.Quantity > 1 || i.UnitCost > 0)
                .ToList();

            foreach (var key in ModelState.Keys.Where(k => k.StartsWith("Items", StringComparison.Ordinal)).ToList())
            {
                ModelState.Remove(key);
            }

            if (model.Items.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Add at least one product to the purchase.");
            }

            if (model.Items.GroupBy(i => i.ProductId).Any(g => g.Key > 0 && g.Count() > 1))
            {
                ModelState.AddModelError(string.Empty, "Each product can appear only once per purchase.");
            }

            if (model.Items.Any(i => i.ProductId <= 0))
            {
                ModelState.AddModelError(string.Empty, "Choose a product for every purchase line.");
            }

            if (model.Items.Any(i => i.Quantity <= 0))
            {
                ModelState.AddModelError(string.Empty, "Every quantity must be at least 1.");
            }

            if (model.Items.Any(i => i.UnitCost < 0))
            {
                ModelState.AddModelError(string.Empty, "Unit cost cannot be negative.");
            }

            var supplier = model.SupplierId is > 0
                ? await _db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == model.SupplierId)
                : null;

            if (supplier is null)
            {
                ModelState.AddModelError(nameof(model.SupplierId), "Choose a valid supplier.");
            }

            var productIds = model.Items.Select(i => i.ProductId).Where(id => id > 0).Distinct().ToList();
            var products = await _db.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            if (products.Count != productIds.Count)
            {
                ModelState.AddModelError(string.Empty, "One or more selected products no longer exist.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateOptionsAsync(model);
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);

            var purchase = new Purchase
            {
                PurchaseNumber = $"PO-{DateTime.Now:yyyyMMdd-HHmmssfff}",
                PurchasedAt = model.PurchasedAt == default ? DateTime.Now : model.PurchasedAt,
                SupplierId = supplier!.Id,
                SupplierName = supplier.Name,
                Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
                RecordedById = user?.Id,
                RecordedByName = user?.FullName
            };

            foreach (var line in model.Items)
            {
                var product = products[line.ProductId];

                purchase.Items.Add(new PurchaseItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Quantity = line.Quantity,
                    UnitCost = line.UnitCost
                });

                // Stock arrives on the shelf at the moment the purchase is recorded.
                product.StockQuantity += line.Quantity;

                // The latest landed cost becomes the product's cost price.
                if (line.UnitCost > 0)
                {
                    product.CostPrice = line.UnitCost;
                }
            }

            purchase.TotalAmount = purchase.Items.Sum(i => i.LineTotal);

            _db.Purchases.Add(purchase);
            await _db.SaveChangesAsync();
            await _stockNotifications.BroadcastAsync();

            TempData["Success"] =
                $"Purchase {purchase.PurchaseNumber} recorded — {purchase.Items.Sum(i => i.Quantity)} unit(s) added to stock.";
            return RedirectToAction(nameof(Details), new { id = purchase.Id });
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var purchase = await _db.Purchases.AsNoTracking()
                .Include(p => p.Supplier)
                .Include(p => p.Items)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (purchase is null)
            {
                return NotFound();
            }

            return View(purchase);
        }

        private async Task PopulateOptionsAsync(PurchaseCreateViewModel model)
        {
            model.Suppliers = await SupplierOptionsAsync();

            var products = await _cache.GetOrCreateAsync<IReadOnlyList<ProductOption>>(
                CacheKeys.ProductOptions,
                async token => await _db.Products.AsNoTracking()
                    .OrderBy(p => p.Name)
                    .Select(p => new ProductOption
                    {
                        Id = p.Id,
                        Name = p.Name,
                        Sku = p.Sku,
                        Unit = p.Unit,
                        CostPrice = p.CostPrice,
                        StockQuantity = p.StockQuantity,
                        SupplierId = p.SupplierId
                    })
                    .ToListAsync(token),
                _cacheSettings.CatalogueTtl);

            model.Products = products;

            foreach (var line in model.Items)
            {
                var product = products.FirstOrDefault(p => p.Id == line.ProductId);
                if (product is not null && line.UnitCost <= 0)
                {
                    line.UnitCost = product.CostPrice;
                }
            }
        }

        private Task<IReadOnlyList<SelectListItem>> SupplierOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            return _cache.GetOrCreateAsync<IReadOnlyList<SelectListItem>>(
                CacheKeys.SupplierOptions,
                async token =>
                {
                    var suppliers = await _db.Suppliers.AsNoTracking()
                        .OrderBy(s => s.Name)
                        .Select(s => new { s.Id, s.Name })
                        .ToListAsync(token);

                    return suppliers
                        .Select(s => new SelectListItem(s.Name, s.Id.ToString()))
                        .ToList();
                },
                _cacheSettings.CatalogueTtl,
                cancellationToken);
        }
    }
}

using Microsoft.AspNetCore.Authorization;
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
    /// <summary>Shop-owner catalogue management for products.</summary>
    [Authorize(Roles = RoleNames.Admin)]
    public class ProductsController : Controller
    {
        private const int PageSize = 12;

        private readonly ApplicationDbContext _db;
        private readonly IStockNotificationService _stockNotifications;
        private readonly ICacheService _cache;
        private readonly CacheSettings _cacheSettings;

        public ProductsController(
            ApplicationDbContext db,
            IStockNotificationService stockNotifications,
            ICacheService cache,
            IOptions<CacheSettings> cacheSettings)
        {
            _db = db;
            _stockNotifications = stockNotifications;
            _cache = cache;
            _cacheSettings = cacheSettings.Value;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search, int? categoryId, string? status, int page = 1)
        {
            page = Math.Max(1, page);

            var allProducts = _db.Products.AsNoTracking();
            var query = allProducts;

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(p =>
                    p.Name.Contains(term) ||
                    p.Sku.Contains(term) ||
                    (p.Supplier != null && p.Supplier.Name.Contains(term)));
            }

            if (categoryId is > 0)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }

            query = status switch
            {
                "out" => query.Where(p => p.StockQuantity <= 0),
                "low" => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel),
                "in" => query.Where(p => p.StockQuantity > p.ReorderLevel),
                _ => query
            };

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Min(page, totalPages);

            var rows = await query
                .OrderBy(p => p.Name)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(p => new ProductRow
                {
                    Id = p.Id,
                    Name = p.Name,
                    Sku = p.Sku,
                    CategoryName = p.Category.Name,
                    SupplierName = p.Supplier != null ? p.Supplier.Name : null,
                    CostPrice = p.CostPrice,
                    SellingPrice = p.SellingPrice,
                    StockQuantity = p.StockQuantity,
                    ReorderLevel = p.ReorderLevel,
                    Unit = p.Unit
                })
                .ToListAsync();

            var vm = new ProductListViewModel
            {
                Search = search,
                CategoryId = categoryId,
                Status = status,
                Categories = await CategoryOptionsAsync(),
                Results = new PagedList<ProductRow>
                {
                    Items = rows,
                    Page = page,
                    PageSize = PageSize,
                    TotalCount = totalCount
                },
                TotalProducts = await allProducts.CountAsync(),
                InStockCount = await allProducts.CountAsync(p => p.StockQuantity > p.ReorderLevel),
                LowStockCount = await allProducts.CountAsync(p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel),
                OutOfStockCount = await allProducts.CountAsync(p => p.StockQuantity <= 0),
                StockValue = await allProducts
                    .Select(p => (decimal?)(p.CostPrice * p.StockQuantity))
                    .SumAsync() ?? 0m
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var vm = new ProductFormViewModel();
            await PopulateOptionsAsync(vm);
            return View("Form", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProductFormViewModel model)
        {
            Normalize(model);

            if (await _db.Products.AnyAsync(p => p.Sku == model.Sku))
            {
                ModelState.AddModelError(nameof(model.Sku), "Another product already uses this SKU.");
            }

            if (!await _db.Categories.AnyAsync(c => c.Id == model.CategoryId))
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Choose a valid category.");
            }

            if (model.SupplierId is > 0 && !await _db.Suppliers.AnyAsync(s => s.Id == model.SupplierId))
            {
                ModelState.AddModelError(nameof(model.SupplierId), "Choose a valid supplier.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateOptionsAsync(model);
                return View("Form", model);
            }

            var product = new Product
            {
                Name = model.Name,
                Sku = model.Sku,
                Description = model.Description,
                CategoryId = model.CategoryId,
                SupplierId = model.SupplierId is > 0 ? model.SupplierId : null,
                CostPrice = model.CostPrice,
                SellingPrice = model.SellingPrice,
                StockQuantity = model.StockQuantity,
                ReorderLevel = model.ReorderLevel,
                Unit = model.Unit,
                CreatedAt = DateTime.UtcNow
            };

            _db.Products.Add(product);
            await _db.SaveChangesAsync();
            await _stockNotifications.BroadcastAsync();

            TempData["Success"] = $"'{product.Name}' was added to the catalogue.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (product is null)
            {
                return NotFound();
            }

            var vm = new ProductFormViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Sku = product.Sku,
                Description = product.Description,
                CategoryId = product.CategoryId,
                SupplierId = product.SupplierId,
                CostPrice = product.CostPrice,
                SellingPrice = product.SellingPrice,
                StockQuantity = product.StockQuantity,
                ReorderLevel = product.ReorderLevel,
                Unit = product.Unit
            };

            await PopulateOptionsAsync(vm);
            return View("Form", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProductFormViewModel model)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            Normalize(model);

            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product is null)
            {
                return NotFound();
            }

            if (await _db.Products.AnyAsync(p => p.Sku == model.Sku && p.Id != id))
            {
                ModelState.AddModelError(nameof(model.Sku), "Another product already uses this SKU.");
            }

            if (!await _db.Categories.AnyAsync(c => c.Id == model.CategoryId))
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Choose a valid category.");
            }

            if (model.SupplierId is > 0 && !await _db.Suppliers.AnyAsync(s => s.Id == model.SupplierId))
            {
                ModelState.AddModelError(nameof(model.SupplierId), "Choose a valid supplier.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateOptionsAsync(model);
                return View("Form", model);
            }

            product.Name = model.Name;
            product.Sku = model.Sku;
            product.Description = model.Description;
            product.CategoryId = model.CategoryId;
            product.SupplierId = model.SupplierId is > 0 ? model.SupplierId : null;
            product.CostPrice = model.CostPrice;
            product.SellingPrice = model.SellingPrice;
            product.StockQuantity = model.StockQuantity;
            product.ReorderLevel = model.ReorderLevel;
            product.Unit = model.Unit;

            await _db.SaveChangesAsync();
            await _stockNotifications.BroadcastAsync();

            TempData["Success"] = $"'{product.Name}' was updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product is null)
            {
                return NotFound();
            }

            if (await _db.SaleItems.AnyAsync(i => i.ProductId == id))
            {
                TempData["Error"] = $"'{product.Name}' is used in sales history and cannot be deleted. Edit it instead.";
                return RedirectToAction(nameof(Index));
            }

            if (await _db.PurchaseItems.AnyAsync(i => i.ProductId == id))
            {
                TempData["Error"] = $"'{product.Name}' is used in purchase records and cannot be deleted. Edit it instead.";
                return RedirectToAction(nameof(Index));
            }

            _db.Products.Remove(product);
            await _db.SaveChangesAsync();
            await _stockNotifications.BroadcastAsync();

            TempData["Success"] = $"'{product.Name}' was removed from the catalogue.";
            return RedirectToAction(nameof(Index));
        }

        private static void Normalize(ProductFormViewModel model)
        {
            model.Name = (model.Name ?? string.Empty).Trim();
            model.Sku = (model.Sku ?? string.Empty).Trim().ToUpperInvariant();
            model.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
            model.Unit = string.IsNullOrWhiteSpace(model.Unit) ? "pcs" : model.Unit.Trim();
            model.CostPrice = Math.Max(0m, model.CostPrice);
            model.SellingPrice = Math.Max(0m, model.SellingPrice);
            model.StockQuantity = Math.Max(0, model.StockQuantity);
            model.ReorderLevel = Math.Max(0, model.ReorderLevel);
        }

        private async Task PopulateOptionsAsync(ProductFormViewModel model)
        {
            model.Categories = await CategoryOptionsAsync();

            model.Suppliers = await _cache.GetOrCreateAsync<IReadOnlyList<SelectListItem>>(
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
                _cacheSettings.CatalogueTtl);
        }

        private Task<IReadOnlyList<SelectListItem>> CategoryOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            return _cache.GetOrCreateAsync<IReadOnlyList<SelectListItem>>(
                CacheKeys.CategoryOptions,
                async token =>
                {
                    var categories = await _db.Categories.AsNoTracking()
                        .OrderBy(c => c.Name)
                        .Select(c => new { c.Id, c.Name })
                        .ToListAsync(token);

                    return categories
                        .Select(c => new SelectListItem(c.Name, c.Id.ToString()))
                        .ToList();
                },
                _cacheSettings.CatalogueTtl,
                cancellationToken);
        }
    }
}

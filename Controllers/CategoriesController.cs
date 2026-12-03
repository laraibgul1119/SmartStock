using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.ViewModels;

namespace SmartStock.Controllers
{
    /// <summary>Shop-owner management of product categories.</summary>
    [Authorize(Roles = RoleNames.Admin)]
    public class CategoriesController : Controller
    {
        private const int PageSize = 20;

        private readonly ApplicationDbContext _db;

        public CategoriesController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int page = 1)
        {
            page = Math.Max(1, page);

            var query = _db.Categories.AsNoTracking();
            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Min(page, totalPages);

            var rows = await query
                .OrderBy(c => c.Name)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(c => new CategoryRow
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description,
                    ProductCount = c.Products.Count,
                    UnitsInStock = c.Products.Sum(p => (int?)p.StockQuantity) ?? 0
                })
                .ToListAsync();

            var vm = new CategoryListViewModel
            {
                Results = new PagedList<CategoryRow>
                {
                    Items = rows,
                    Page = page,
                    PageSize = PageSize,
                    TotalCount = total
                },
                TotalCategories = total,
                TotalProducts = await _db.Products.CountAsync()
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult Create() => View("Form", new CategoryFormViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CategoryFormViewModel model)
        {
            model.Name = (model.Name ?? string.Empty).Trim();
            model.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();

            if (await _db.Categories.AnyAsync(c => c.Name == model.Name))
            {
                ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
            }

            if (!ModelState.IsValid)
            {
                return View("Form", model);
            }

            _db.Categories.Add(new Category { Name = model.Name, Description = model.Description });
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Category '{model.Name}' was added.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            if (category is null)
            {
                return NotFound();
            }

            return View("Form", new CategoryFormViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description,
                ProductCount = await _db.Products.CountAsync(p => p.CategoryId == id)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, CategoryFormViewModel model)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id);
            if (category is null)
            {
                return NotFound();
            }

            model.Name = (model.Name ?? string.Empty).Trim();
            model.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();

            if (await _db.Categories.AnyAsync(c => c.Name == model.Name && c.Id != id))
            {
                ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
            }

            if (!ModelState.IsValid)
            {
                model.ProductCount = await _db.Products.CountAsync(p => p.CategoryId == id);
                return View("Form", model);
            }

            category.Name = model.Name;
            category.Description = model.Description;
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Category '{category.Name}' was updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id);
            if (category is null)
            {
                return NotFound();
            }

            var productCount = await _db.Products.CountAsync(p => p.CategoryId == id);
            if (productCount > 0)
            {
                TempData["Error"] = $"'{category.Name}' still contains {productCount} product(s). Move or delete them first.";
                return RedirectToAction(nameof(Index));
            }

            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Category '{category.Name}' was removed.";
            return RedirectToAction(nameof(Index));
        }
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.ViewModels;

namespace SmartStock.Controllers
{
    /// <summary>Shop-owner management of suppliers.</summary>
    [Authorize(Roles = RoleNames.Admin)]
    public class SuppliersController : Controller
    {
        private const int PageSize = 20;

        private readonly ApplicationDbContext _db;

        public SuppliersController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            page = Math.Max(1, page);

            var allSuppliers = _db.Suppliers.AsNoTracking();
            var query = allSuppliers;

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(s =>
                    s.Name.Contains(term) ||
                    (s.ContactPerson != null && s.ContactPerson.Contains(term)) ||
                    (s.Phone != null && s.Phone.Contains(term)) ||
                    (s.Email != null && s.Email.Contains(term)));
            }

            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Min(page, totalPages);

            var rows = await query
                .OrderBy(s => s.Name)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(s => new SupplierRow
                {
                    Id = s.Id,
                    Name = s.Name,
                    ContactPerson = s.ContactPerson,
                    Phone = s.Phone,
                    Email = s.Email,
                    ProductCount = s.Products.Count
                })
                .ToListAsync();

            var vm = new SupplierListViewModel
            {
                Search = search,
                Results = new PagedList<SupplierRow>
                {
                    Items = rows,
                    Page = page,
                    PageSize = PageSize,
                    TotalCount = total
                },
                TotalSuppliers = await allSuppliers.CountAsync(),
                ProductsSupplied = await _db.Products.CountAsync(p => p.SupplierId != null)
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult Create() => View("Form", new SupplierFormViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SupplierFormViewModel model)
        {
            Normalize(model);

            if (await _db.Suppliers.AnyAsync(s => s.Name == model.Name))
            {
                ModelState.AddModelError(nameof(model.Name), "A supplier with this name already exists.");
            }

            if (!ModelState.IsValid)
            {
                return View("Form", model);
            }

            _db.Suppliers.Add(new Supplier
            {
                Name = model.Name,
                ContactPerson = model.ContactPerson,
                Phone = model.Phone,
                Email = model.Email
            });
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Supplier '{model.Name}' was added.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var supplier = await _db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
            if (supplier is null)
            {
                return NotFound();
            }

            return View("Form", new SupplierFormViewModel
            {
                Id = supplier.Id,
                Name = supplier.Name,
                ContactPerson = supplier.ContactPerson,
                Phone = supplier.Phone,
                Email = supplier.Email,
                ProductCount = await _db.Products.CountAsync(p => p.SupplierId == id)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, SupplierFormViewModel model)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            var supplier = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id);
            if (supplier is null)
            {
                return NotFound();
            }

            Normalize(model);

            if (await _db.Suppliers.AnyAsync(s => s.Name == model.Name && s.Id != id))
            {
                ModelState.AddModelError(nameof(model.Name), "A supplier with this name already exists.");
            }

            if (!ModelState.IsValid)
            {
                model.ProductCount = await _db.Products.CountAsync(p => p.SupplierId == id);
                return View("Form", model);
            }

            supplier.Name = model.Name;
            supplier.ContactPerson = model.ContactPerson;
            supplier.Phone = model.Phone;
            supplier.Email = model.Email;
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Supplier '{supplier.Name}' was updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var supplier = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id);
            if (supplier is null)
            {
                return NotFound();
            }

            var productCount = await _db.Products.CountAsync(p => p.SupplierId == id);
            if (productCount > 0)
            {
                TempData["Error"] = $"'{supplier.Name}' supplies {productCount} product(s). Reassign them before deleting the supplier.";
                return RedirectToAction(nameof(Index));
            }

            _db.Suppliers.Remove(supplier);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Supplier '{supplier.Name}' was removed.";
            return RedirectToAction(nameof(Index));
        }

        private static void Normalize(SupplierFormViewModel model)
        {
            model.Name = (model.Name ?? string.Empty).Trim();
            model.ContactPerson = string.IsNullOrWhiteSpace(model.ContactPerson) ? null : model.ContactPerson.Trim();
            model.Phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();
            model.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        }
    }
}

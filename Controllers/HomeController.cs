using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartStock.Data;
using SmartStock.Models;
using SmartStock.Services.Caching;
using SmartStock.ViewModels;
using System.Diagnostics;

namespace SmartStock.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ICacheService _cache;
        private readonly CacheSettings _cacheSettings;

        public HomeController(
            ApplicationDbContext db,
            ICacheService cache,
            IOptions<CacheSettings> cacheSettings)
        {
            _db = db;
            _cache = cache;
            _cacheSettings = cacheSettings.Value;
        }

        public async Task<IActionResult> Index()
        {
            var vm = await _cache.GetOrCreateAsync(
                CacheKeys.HomeDashboard,
                BuildHomeAsync,
                _cacheSettings.DefaultTtl,
                HttpContext.RequestAborted);

            return View(vm);
        }

        private async Task<HomeViewModel> BuildHomeAsync(CancellationToken cancellationToken)
        {
            var today = DateTime.Today;
            var weekAgo = today.AddDays(-6);

            var products = _db.Products.AsNoTracking();
            var sales = _db.Sales.AsNoTracking();

            return new HomeViewModel
            {
                TotalProducts = await products.CountAsync(cancellationToken),
                CategoryCount = await _db.Categories.AsNoTracking().CountAsync(cancellationToken),
                SupplierCount = await _db.Suppliers.AsNoTracking().CountAsync(cancellationToken),
                TotalUnitsInStock = await products.SumAsync(p => p.StockQuantity, cancellationToken),
                LowStockCount = await products.CountAsync(
                    p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel, cancellationToken),
                OutOfStockCount = await products.CountAsync(p => p.StockQuantity <= 0, cancellationToken),
                SalesToday = await sales.CountAsync(s => s.SoldAt >= today, cancellationToken),
                RevenueToday = await sales.Where(s => s.SoldAt >= today).SumAsync(s => s.TotalAmount, cancellationToken),
                SalesWeek = await sales.CountAsync(s => s.SoldAt >= weekAgo, cancellationToken),
                RevenueWeek = await sales.Where(s => s.SoldAt >= weekAgo).SumAsync(s => s.TotalAmount, cancellationToken)
            };
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
                StatusCode = 500,
                Message = "An unexpected error occurred while processing your request."
            });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult StatusCodePage(int code)
        {
            var message = code switch
            {
                400 => "The request could not be understood.",
                401 => "You need to sign in to continue.",
                403 => "You do not have permission to access this resource.",
                404 => "The page you are looking for could not be found.",
                408 => "The request timed out. Please try again.",
                429 => "Too many requests. Please wait a moment and try again.",
                _ => "Something went wrong while handling your request."
            };

            if (code == 401)
            {
                return RedirectToAction("Login", "Account", new { returnUrl = HttpContext.Request.Path });
            }

            if (code == 403)
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            Response.StatusCode = code;
            return View("StatusCode", new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
                StatusCode = code,
                Message = message
            });
        }
    }
}

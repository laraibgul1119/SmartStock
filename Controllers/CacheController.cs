using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartStock.Models;
using SmartStock.Services.Caching;

namespace SmartStock.Controllers;

/// <summary>
/// Small diagnostics surface for the in-memory cache. Owners can inspect hit
/// rate/entry count and clear the cache without restarting the app.
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public sealed class CacheController : Controller
{
    private readonly ICacheService _cache;

    public CacheController(ICacheService cache)
    {
        _cache = cache;
    }

    [HttpGet]
    public IActionResult Index() => Json(_cache.GetStatistics());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        _cache.RemoveByPrefix(CacheKeys.Prefix);
        return Json(new { cleared = true });
    }
}

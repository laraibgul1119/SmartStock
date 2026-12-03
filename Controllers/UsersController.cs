using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartStock.Models;
using SmartStock.ViewModels;

namespace SmartStock.Controllers
{
    /// <summary>Shop-owner account administration for cashiers and other owners.</summary>
    [Authorize(Roles = RoleNames.Admin)]
    public class UsersController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public UsersController(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            var users = await _userManager.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync();

            var rows = new List<UserRow>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                rows.Add(new UserRow
                {
                    Id = user.Id,
                    FullName = string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "Account" : user.FullName,
                    Email = user.Email ?? user.UserName ?? string.Empty,
                    Role = roles.FirstOrDefault() ?? "No role",
                    IsCurrentUser = currentUser?.Id == user.Id
                });
            }

            rows = rows
                .OrderBy(r => r.Role == RoleNames.Admin ? 0 : 1)
                .ThenBy(r => r.FullName)
                .ToList();

            return View(new UserListViewModel
            {
                Users = rows,
                AdminCount = rows.Count(r => r.Role == RoleNames.Admin),
                CashierCount = rows.Count(r => r.Role == RoleNames.Cashier)
            });
        }

        [HttpGet]
        public IActionResult Create() => View(new CreateUserViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateUserViewModel model)
        {
            if (model.Role != RoleNames.Admin && model.Role != RoleNames.Cashier)
            {
                ModelState.AddModelError(nameof(model.Role), "Choose a valid role.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = new ApplicationUser
            {
                FullName = model.FullName.Trim(),
                UserName = model.Email.Trim(),
                Email = model.Email.Trim(),
                EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                return View(model);
            }

            await _userManager.AddToRoleAsync(user, model.Role);

            TempData["Success"] = $"{user.FullName} can now sign in as a {model.Role.ToLowerInvariant()}.";
            return RedirectToAction(nameof(Index));
        }
    }
}

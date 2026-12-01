using Microsoft.AspNetCore.Mvc;
using SmartStock.Services;
using SmartStock.ViewModels;

namespace SmartStock.ViewComponents;

/// <summary>
/// Renders the cashier's session-backed quick-sale cart. The same component is
/// re-rendered by the cart endpoints after every add/update/remove, which keeps
/// the cart panel in sync without a full page refresh.
/// </summary>
public sealed class CartSummaryViewComponent : ViewComponent
{
    private readonly ICartService _cart;

    public CartSummaryViewComponent(ICartService cart)
    {
        _cart = cart;
    }

    public IViewComponentResult Invoke()
    {
        return View(new CartSummaryViewModel { Items = _cart.Items });
    }
}

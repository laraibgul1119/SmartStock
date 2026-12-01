using SmartStock.Models;

namespace SmartStock.Services;

/// <summary>
/// Session-backed shopping cart used by the cashier's quick-sale flow.
/// The cart survives page navigation for the life of the browser session
/// and is cleared automatically when the session expires.
/// </summary>
public interface ICartService
{
    IReadOnlyList<CartItem> Items { get; }
    int UnitCount { get; }
    decimal Subtotal { get; }

    void Add(CartItem item, int quantity);
    void SetQuantity(int productId, int quantity);
    void Remove(int productId);
    void Clear();
}

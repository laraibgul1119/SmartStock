namespace SmartStock.Models;

/// <summary>
/// One line in the session-backed quick-sale cart.
/// Prices are snapshotted when the item is added; stock is re-checked at checkout.
/// </summary>
public sealed class CartItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int AvailableStock { get; set; }

    public decimal LineTotal => UnitPrice * Quantity;

    public bool IsUnavailable => AvailableStock < Quantity;
}

using SmartStock.Models;

namespace SmartStock.ViewModels;

/// <summary>Data rendered by the <c>CartSummary</c> view component.</summary>
public sealed class CartSummaryViewModel
{
    public IReadOnlyList<CartItem> Items { get; init; } = Array.Empty<CartItem>();
    public decimal Subtotal => Items.Sum(i => i.LineTotal);
    public int UnitCount => Items.Sum(i => i.Quantity);
}

using System.Text.Json;
using SmartStock.Models;

namespace SmartStock.Services;

public sealed class CartService : ICartService
{
    private const string SessionKey = "SmartStock.QuickSale.Cart";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpContextAccessor _httpContextAccessor;

    public CartService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ISession Session =>
        _httpContextAccessor.HttpContext?.Session
        ?? throw new InvalidOperationException(
            "No HTTP session is available. Ensure UseSession() is registered in Program.cs.");

    public IReadOnlyList<CartItem> Items => Load();

    public int UnitCount => Load().Sum(i => i.Quantity);

    public decimal Subtotal => Load().Sum(i => i.LineTotal);

    public void Add(CartItem item, int quantity)
    {
        if (quantity <= 0 || item.AvailableStock <= 0)
        {
            return;
        }

        var items = Load();
        var existing = items.FirstOrDefault(i => i.ProductId == item.ProductId);

        if (existing is null)
        {
            item.Quantity = Math.Min(quantity, item.AvailableStock);
            items.Add(item);
        }
        else
        {
            existing.Name = item.Name;
            existing.Sku = item.Sku;
            existing.UnitPrice = item.UnitPrice;
            existing.AvailableStock = item.AvailableStock;
            existing.Quantity = Math.Min(existing.Quantity + quantity, item.AvailableStock);
        }

        Save(items);
    }

    public void SetQuantity(int productId, int quantity)
    {
        var items = Load();
        var item = items.FirstOrDefault(i => i.ProductId == productId);

        if (item is null)
        {
            return;
        }

        if (quantity <= 0)
        {
            items.Remove(item);
        }
        else
        {
            item.Quantity = Math.Min(quantity, item.AvailableStock);
        }

        Save(items);
    }

    public void Remove(int productId)
    {
        var items = Load();
        var removed = items.RemoveAll(i => i.ProductId == productId);

        if (removed > 0)
        {
            Save(items);
        }
    }

    public void Clear() => Session.Remove(SessionKey);

    private List<CartItem> Load()
    {
        var json = Session.GetString(SessionKey);

        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<CartItem>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<CartItem>>(json, JsonOptions)
                ?? new List<CartItem>();
        }
        catch (JsonException)
        {
            // Corrupt/old session payload - start a clean cart.
            Session.Remove(SessionKey);
            return new List<CartItem>();
        }
    }

    private void Save(List<CartItem> items)
    {
        if (items.Count == 0)
        {
            Session.Remove(SessionKey);
            return;
        }

        Session.SetString(SessionKey, JsonSerializer.Serialize(items, JsonOptions));
    }
}

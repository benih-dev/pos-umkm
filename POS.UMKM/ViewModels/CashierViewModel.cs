using PosUmkm.Core.Models;
using PosUmkm.Core.Services;

namespace PosUmkm.ViewModels;

public sealed class CashierViewModel
{
    private readonly List<CartItem> items = [];
    public IReadOnlyList<CartItem> Items => items;
    public long Discount { get; private set; }
    public long Subtotal => Checkout.Subtotal(items);
    public long Total => Checkout.Total(items, Discount);

    public void Add(Product product)
    {
        int index = items.FindIndex(item => item.Product.Id == product.Id);
        if (index < 0)
        {
            var item = new CartItem(product, 1);
            Checkout.Subtotal(items.Append(item));
            items.Add(item);
        }
        else
            Update(index, checked(items[index].Quantity + 1), items[index].DiscountPerUnit);
    }

    public void Update(int index, int quantity, long discountPerUnit)
    {
        var updated = items[index] with { Quantity = quantity, DiscountPerUnit = discountPerUnit };
        Checkout.Subtotal(items.Select((item, i) => i == index ? updated : item));
        items[index] = updated;
        Discount = Math.Min(Discount, Subtotal);
    }

    public void Remove(int index)
    {
        items.RemoveAt(index);
        Discount = Math.Min(Discount, Subtotal);
    }

    public void SetDiscount(long discount)
    {
        Checkout.Total(items, discount);
        Discount = discount;
    }

    public void Clear()
    {
        items.Clear();
        Discount = 0;
    }

    public void RefreshProducts(IReadOnlyList<Product> products)
    {
        var byId = products.ToDictionary(product => product.Id);
        items.RemoveAll(item => !byId.ContainsKey(item.Product.Id));
        for (int i = 0; i < items.Count; i++)
        {
            var product = byId[items[i].Product.Id];
            items[i] = items[i] with { Product = product, DiscountPerUnit = Math.Min(product.Price, items[i].DiscountPerUnit) };
        }
        Discount = Math.Min(Discount, Subtotal);
    }
}

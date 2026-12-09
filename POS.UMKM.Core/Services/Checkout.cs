using PosUmkm.Core.Models;

namespace PosUmkm.Core.Services;

public static class Checkout
{
    public static long Subtotal(IEnumerable<CartItem> items) => items.Sum(item =>
    {
        if (item.Quantity < 1 || item.Product.Price < 0 ||
            item.DiscountPerUnit < 0 || item.DiscountPerUnit > item.Product.Price)
            throw new ArgumentException("Jumlah atau diskon barang tidak valid.");
        return item.Subtotal;
    });

    public static long Total(IEnumerable<CartItem> items, long discount)
    {
        long subtotal = Subtotal(items);
        if (discount < 0 || discount > subtotal)
            throw new ArgumentException("Diskon transaksi tidak boleh melebihi subtotal.");
        return subtotal - discount;
    }

    public static Sale Create(IReadOnlyList<CartItem> items, long discount, long cash,
        string storeName, DateTimeOffset soldAt)
    {
        if (items.Count == 0)
            throw new ArgumentException("Keranjang masih kosong.");
        long total = Total(items, discount);
        if (cash < total)
            throw new ArgumentException("Uang tunai belum cukup.");
        return new Sale(0, soldAt, storeName,
            items.Select(item => new SaleLine(item.Product.Name, item.Quantity, item.Product.Price, item.DiscountPerUnit)).ToArray(),
            discount, total, cash);
    }
}

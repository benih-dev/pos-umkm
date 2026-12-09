using PosUmkm.Core.Models;
using PosUmkm.Core.Services;
using Xunit;

namespace PosUmkm.Tests;

public class CheckoutTests
{
    private static readonly Product Coffee = new(1, "Kopi Susu", 15_000, "Minuman", "8990000000011");
    private static readonly CartItem[] Items = [new(Coffee, 2, 2_000), new(Coffee, 1)];

    [Fact]
    public void AppliesBothDiscountsAndCalculatesChange()
    {
        var sale = Checkout.Create(Items, 1_000, 50_000, "Warung Kita", DateTimeOffset.Now) with { Id = 7 };
        Assert.Equal(40_000, sale.Total);
        Assert.Equal(10_000, sale.Change);
        Assert.Equal(26_000, sale.Lines[0].Subtotal);
        Assert.Contains("Diskon/satuan: Rp2.000", Receipt.Format(sale));
        Assert.Contains("Struk #7", Receipt.Format(sale));
        Assert.Contains("Harga awal/satuan: Rp15.000", Receipt.Format(sale));
        Assert.Contains("2 x Rp13.000 = Rp26.000", Receipt.Format(sale));
        Assert.Contains("1 x Rp15.000 = Rp15.000", Receipt.Format(sale));
    }

    [Fact]
    public void RejectsEmptyCartOrInsufficientCash()
    {
        Assert.Throws<ArgumentException>(() => Checkout.Create([], 0, 0, "Warung", DateTimeOffset.Now));
        Assert.Throws<ArgumentException>(() => Checkout.Create(Items, 0, 40_999, "Warung", DateTimeOffset.Now));
    }

    [Fact]
    public void RejectsInvalidDiscounts()
    {
        Assert.Throws<ArgumentException>(() => Checkout.Total(Items, 41_001));
        Assert.Throws<ArgumentException>(() => Checkout.Total(Items, -1));
        Assert.Throws<ArgumentException>(() => Checkout.Total([new(Coffee, 1, 15_001)], 0));
        Assert.Equal(0, Checkout.Total(Items, 41_000));
    }
}

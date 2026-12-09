using Microsoft.Data.Sqlite;
using PosUmkm.Core.Models;
using PosUmkm.Core.Services;
using Xunit;

namespace PosUmkm.Tests;

public sealed class DatabaseTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("pos-umkm-tests-").FullName;

    [Fact]
    public void TracksSalesByLocalDayAndPreservesReceiptsAfterProductDeletion()
    {
        var db = Create();
        var product = db.GetProducts()[0];
        var time = new DateTimeOffset(2026, 6, 8, 0, 30, 0, TimeSpan.FromHours(7));
        db.RecordSale([new CartItem(product, 1)], 0, 20_000, time.AddHours(-1));
        var sale = db.RecordSale([new CartItem(product, 2, 2_000)], 1_000, 30_000, time);
        db.DeleteProduct(product.Id);
        db.Initialize();

        var report = db.GetReport(new DateOnly(2026, 6, 8));
        Assert.Equal(25_000, report.Total);
        Assert.Equal(new ProductRank(product.Name, 2), Assert.Single(report.BestSellers));
        Assert.Equal(sale.Id, Assert.Single(report.Sales).Id);
        Assert.Equal(sale.Lines[0], Assert.Single(db.GetSale(sale.Id)!.Lines));
        Assert.True(time.EqualsExact(report.Sales[0].SoldAt));
        Assert.Contains("08 Jun 2026, 00:30", Receipt.Format(db.GetSale(sale.Id)!));
        Assert.DoesNotContain(db.GetProducts(), p => p.Id == product.Id);
    }

    [Fact]
    public void SaleUsesTheItemsTotalAndChangeShownInPaymentSnapshot()
    {
        var db = Create();
        var products = db.GetProducts();
        List<CartItem> cart = [new(products[0], 2, 1_000)];
        var snapshot = new CashierFlow().TryBeginPayment(cart, 500)!;
        cart[0] = cart[0] with { Quantity = 3 };
        cart.Add(new(products[1], 1));

        const long cash = 40_000;
        var sale = db.RecordSale(snapshot.Items, snapshot.Discount, cash, DateTimeOffset.Now, requireUnchangedPrices: true);

        Assert.Equal(27_500, snapshot.Total);
        Assert.Equal(snapshot.Total, sale.Total);
        Assert.Equal(cash - snapshot.Total, sale.Change);
        Assert.Equal(2, Assert.Single(db.GetSale(sale.Id)!.Lines).Quantity);
    }

    [Fact]
    public void RecordsCurrentPriceWhenCartContainsAnOlderPrice()
    {
        var db = Create();
        var cached = db.GetProducts()[0];
        db.SaveProduct(cached with { Price = 18_000 });

        var sale = db.RecordSale([new(cached, 2, 1_000)], 500, 40_000, DateTimeOffset.Now);

        Assert.Equal(18_000, Assert.Single(sale.Lines).UnitPrice);
        Assert.Equal(33_500, db.GetSale(sale.Id)!.Total);
        Assert.Equal(6_500, sale.Change);
    }

    [Fact]
    public void RejectsPriceChangesWhenTheCustomerHasAlreadySeenTheTotal()
    {
        var db = Create();
        var cached = db.GetProducts()[0];
        db.SaveProduct(cached with { Price = 18_000 });
        var time = DateTimeOffset.Now;

        Assert.Throws<InvalidOperationException>(() =>
            db.RecordSale([new(cached, 1)], 0, 50_000, time, requireUnchangedPrices: true));
        Assert.Empty(db.GetReport(DateOnly.FromDateTime(time.DateTime)).Sales);
    }

    [Fact]
    public void RejectsDeletedCartProductWithoutRecordingAnyPartOfTheSale()
    {
        var db = Create();
        var products = db.GetProducts();
        db.DeleteProduct(products[1].Id);
        var time = DateTimeOffset.Now;

        Assert.Throws<InvalidOperationException>(() =>
            db.RecordSale([new(products[0], 1), new(products[1], 1)], 0, 50_000, time));
        Assert.Empty(db.GetReport(DateOnly.FromDateTime(time.DateTime)).Sales);
    }

    [Fact]
    public void RestoresProductsSettingsAndSalesAndRejectsUnrelatedDatabase()
    {
        var db = Create();
        string backup = Path.Combine(folder, "backup.sqlite");
        string unrelated = Path.Combine(folder, "unrelated.sqlite");
        var product = db.GetProducts()[0];
        db.SaveSettings(new ShopSettings("Toko Baru", [1, 2], "printer"));
        db.SaveProduct(product with { Price = 42_000, Photo = [3, 4] });
        var sale = db.RecordSale([new(product, 1)], 0, 50_000, DateTimeOffset.Now);
        db.Backup(backup);
        db.DeleteProduct(product.Id);
        db.SaveSettings(new ShopSettings("Hilang"));
        using (var unrelatedDb = new SqliteConnection($"Data Source={unrelated};Pooling=False"))
            unrelatedDb.Open();
        Assert.Throws<InvalidDataException>(() => db.Restore(unrelated));
        Assert.Equal("Hilang", db.GetSettings().Name);
        db.Restore(backup);

        var settings = db.GetSettings();
        Assert.Equal("Toko Baru", settings.Name);
        Assert.Equal(new byte[] { 1, 2 }, settings.Logo);
        Assert.Equal("printer", settings.PrinterId);
        var restored = Assert.Single(db.GetProducts(), p => p.Id == product.Id);
        Assert.Equal(42_000, restored.Price);
        Assert.Equal(new byte[] { 3, 4 }, restored.Photo);
        Assert.Equal("Toko Baru", db.GetSale(sale.Id)!.StoreName);
    }

    [Fact]
    public void RequiresUniqueBarcodeWhenProvided()
    {
        var db = Create();
        var product = db.GetProducts()[0];
        Assert.Throws<ArgumentException>(() => db.SaveProduct(product with { Id = 0 }));
        db.SaveProduct(product with { Id = 0, Barcode = null });
        db.SaveProduct(product with { Id = 0, Barcode = " " });
        Assert.Equal(2, db.GetProducts().Count(p => p.Barcode is null));
    }

    private DatabaseService Create()
    {
        var db = new DatabaseService(Path.Combine(folder, "data.sqlite"));
        db.Initialize();
        return db;
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);
}

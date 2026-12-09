namespace PosUmkm.Core.Models;

public sealed record Product(long Id, string Name, long Price, string Category, string? Barcode, byte[]? Photo = null);

public sealed record CartItem(Product Product, int Quantity, long DiscountPerUnit = 0)
{
    public long Subtotal => checked((Product.Price - DiscountPerUnit) * Quantity);
}

public sealed record ShopSettings(string Name, byte[]? Logo = null, string? PrinterId = null);

public sealed record SaleLine(string Name, int Quantity, long UnitPrice, long DiscountPerUnit)
{
    public long Subtotal => checked((UnitPrice - DiscountPerUnit) * Quantity);
}

public sealed record Sale(long Id, DateTimeOffset SoldAt, string StoreName, IReadOnlyList<SaleLine> Lines,
    long CartDiscount, long Total, long Cash)
{
    public long Change => Cash - Total;
}

public sealed record SaleSummary(long Id, DateTimeOffset SoldAt, long Total);
public sealed record ProductRank(string Name, long Quantity);
public sealed record DailyReport(long Total, IReadOnlyList<ProductRank> BestSellers, IReadOnlyList<SaleSummary> Sales);

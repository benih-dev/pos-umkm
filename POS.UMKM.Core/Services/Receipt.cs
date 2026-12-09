using System.Globalization;
using System.Text;
using PosUmkm.Core.Models;

namespace PosUmkm.Core.Services;

public static class Receipt
{
    private static readonly CultureInfo Indonesian = CultureInfo.GetCultureInfo("id-ID");

    public static string Rupiah(long value) => $"Rp{value.ToString("N0", Indonesian)}";

    public static string Format(Sale sale)
    {
        var receipt = new StringBuilder()
            .AppendLine(sale.StoreName)
            .AppendLine($"Struk #{sale.Id}")
            .AppendLine(sale.SoldAt.ToString("dd MMM yyyy, HH':'mm", Indonesian))
            .AppendLine("--------------------------------");
        foreach (var line in sale.Lines)
        {
            receipt.AppendLine(line.Name);
            if (line.DiscountPerUnit != 0)
                receipt.AppendLine($"Harga awal/satuan: {Rupiah(line.UnitPrice)}")
                    .AppendLine($"Diskon/satuan: {Rupiah(line.DiscountPerUnit)}");
            receipt.AppendLine($"{line.Quantity} x {Rupiah(line.UnitPrice - line.DiscountPerUnit)} = {Rupiah(line.Subtotal)}");
        }
        return receipt.AppendLine("--------------------------------")
            .AppendLine($"Diskon transaksi: {Rupiah(sale.CartDiscount)}")
            .AppendLine($"TOTAL:            {Rupiah(sale.Total)}")
            .AppendLine($"Tunai:            {Rupiah(sale.Cash)}")
            .AppendLine($"Kembalian:        {Rupiah(sale.Change)}")
            .AppendLine()
            .AppendLine("Terima kasih!")
            .ToString();
    }
}

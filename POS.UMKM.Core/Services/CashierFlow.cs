using PosUmkm.Core.Models;

namespace PosUmkm.Core.Services;

public sealed class CashierFlow
{
    private long generation;

    public bool IsScanPending { get; private set; }
    public bool IsPaymentOpen { get; private set; }

    public bool TryStartScan(out long token)
    {
        token = 0;
        if (IsScanPending || IsPaymentOpen)
            return false;

        token = ++generation;
        IsScanPending = true;
        return true;
    }

    public bool TryFinishScan(long token)
    {
        if (!IsScanPending || token != generation)
            return false;

        IsScanPending = false;
        return true;
    }

    public void InvalidateScan()
    {
        IsScanPending = false;
    }

    public PaymentSnapshot? TryBeginPayment(IReadOnlyList<CartItem> items, long discount)
    {
        if (IsScanPending || IsPaymentOpen || items.Count == 0)
            return null;

        var snapshot = new PaymentSnapshot(items, discount);
        IsPaymentOpen = true;
        return snapshot;
    }

    public void EndPayment() => IsPaymentOpen = false;
}

public sealed class PaymentSnapshot
{
    internal PaymentSnapshot(IReadOnlyList<CartItem> items, long discount)
    {
        Items = Array.AsReadOnly(items.ToArray());
        Discount = discount;
        Total = Checkout.Total(Items, Discount);
    }

    public IReadOnlyList<CartItem> Items { get; }
    public long Discount { get; }
    public long Total { get; }
}

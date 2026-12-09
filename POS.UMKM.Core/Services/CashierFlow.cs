namespace PosUmkm.Core.Services;

public sealed class CashierFlow
{
    private long generation;

    public bool IsScanPending { get; private set; }

    public bool TryStartScan(out long token)
    {
        token = 0;
        if (IsScanPending)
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
}

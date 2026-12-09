using PosUmkm.Core.Services;
using Xunit;

namespace PosUmkm.Tests;

public sealed class CashierFlowTests
{
    [Fact]
    public void RejectsScanCompletionAfterPageUnload()
    {
        var flow = new CashierFlow();
        Assert.True(flow.TryStartScan(out long scan));

        flow.InvalidateScan();

        Assert.False(flow.TryFinishScan(scan));
        Assert.False(flow.IsScanPending);
    }

    [Fact]
    public void StaleScanDoesNotCompleteOrClearNewScanAfterReload()
    {
        var flow = new CashierFlow();
        Assert.True(flow.TryStartScan(out long oldScan));
        Assert.False(flow.TryStartScan(out _));
        flow.InvalidateScan();
        Assert.True(flow.TryStartScan(out long newScan));

        Assert.False(flow.TryFinishScan(oldScan));
        Assert.True(flow.IsScanPending);
        Assert.True(flow.TryFinishScan(newScan));
        Assert.False(flow.IsScanPending);
    }
}

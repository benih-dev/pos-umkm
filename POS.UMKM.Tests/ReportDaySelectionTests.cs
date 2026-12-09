using PosUmkm.Core.Services;
using Xunit;

namespace PosUmkm.Tests;

public sealed class ReportDaySelectionTests
{
    private static readonly DateOnly Yesterday = new(2026, 12, 31);
    private static readonly DateOnly Today = new(2027, 1, 1);

    [Fact]
    public void TodayReportFollowsLocalDayAtMidnight()
    {
        Assert.Equal(Today, ReportDaySelection.AfterRollover(Yesterday, Yesterday, Today));
        Assert.Equal(Today, ReportDaySelection.AfterRollover(null, Yesterday, Today));
    }

    [Fact]
    public void HistoricalSelectionIsPreservedAtMidnight()
    {
        var historical = Yesterday.AddDays(-1);
        Assert.Equal(historical, ReportDaySelection.AfterRollover(historical, Yesterday, Today));
    }
}

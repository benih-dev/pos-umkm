namespace PosUmkm.Core.Services;

public static class ReportDaySelection
{
    public static DateOnly AfterRollover(DateOnly? selected, DateOnly previousToday, DateOnly today) =>
        selected is null || selected == previousToday ? today : selected.Value;
}

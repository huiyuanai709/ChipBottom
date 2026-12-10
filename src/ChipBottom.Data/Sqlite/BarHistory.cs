using ChipBottom.ChipCore.Market;

namespace ChipBottom.Data.Sqlite;

public static class BarHistory
{
    public const int FullFetch = 220;
    public const int IncrementalFetch = 30;

    public static int FetchLength(int storedCount) => storedCount == 0 ? FullFetch : IncrementalFetch;

    public static IReadOnlyList<DailyBar> Merge(IReadOnlyList<DailyBar> stored, IReadOnlyList<DailyBar> fetched)
    {
        var map = new Dictionary<DateOnly, DailyBar>();
        foreach (var bar in stored)
            map[bar.Date] = bar;
        foreach (var bar in fetched)
            map[bar.Date] = bar;
        return map.Values.OrderBy(bar => bar.Date).ToArray();
    }
}

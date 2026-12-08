using System.Globalization;
using ChipBottom.ChipCore.Market;

namespace ChipBottom.Data.Csv;

public static class KlineCsv
{
    public static IReadOnlyList<DailyBar> Read(string path)
    {
        var table = CsvTable.Read(path);
        if (table.Count == 0)
            throw new FormatException($"K线文件是空的：{path}");

        var bars = new List<DailyBar>(table.Count);
        foreach (var row in table)
        {
            var dateText = CsvTable.Pick(row, "日期", "date", "trade_date", "时间");
            if (!TryDate(dateText, out var date))
                continue;
            var open = CsvTable.Number(CsvTable.Pick(row, "开盘", "open"));
            var close = CsvTable.Number(CsvTable.Pick(row, "收盘", "close"));
            var high = CsvTable.Number(CsvTable.Pick(row, "最高", "high"));
            var low = CsvTable.Number(CsvTable.Pick(row, "最低", "low"));
            if (open is null || close is null || high is null || low is null)
                continue;
            var volume = CsvTable.Number(CsvTable.Pick(row, "成交量", "volume")) ?? 0;
            var turnover = CsvTable.Number(CsvTable.Pick(row, "换手率", "turnover", "hsl")) ?? double.NaN;
            var amount = CsvTable.Number(CsvTable.Pick(row, "成交额", "amount")) ?? 0;
            bars.Add(new DailyBar(date, open.Value, high.Value, low.Value, close.Value, volume, turnover, amount));
        }

        if (!bars.Any(b => double.IsFinite(b.TurnoverPercent)))
            throw new FormatException($"K线缺少换手率列：{path}");

        return bars
            .GroupBy(b => b.Date)
            .Select(g => g.Last())
            .OrderBy(b => b.Date)
            .ToArray();
    }

    public static void Write(string path, IReadOnlyList<DailyBar> bars)
    {
        CsvTable.Write(
            path,
            ["日期", "开盘", "收盘", "最高", "最低", "成交量", "换手率", "成交额"],
            bars.Select(b => (IReadOnlyList<string>)
            [
                b.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Num(b.Open),
                Num(b.Close),
                Num(b.High),
                Num(b.Low),
                Num(b.Volume),
                Num(b.TurnoverPercent),
                Num(b.Amount),
            ]));
    }

    private static string Num(double value) =>
        double.IsFinite(value) ? value.ToString("0.####", CultureInfo.InvariantCulture) : "";

    private static bool TryDate(string text, out DateOnly date)
    {
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;
        if (DateOnly.TryParseExact(text, "yyyy/MM/dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;
        if (DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;
        return DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}

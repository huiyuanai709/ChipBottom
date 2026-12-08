using ChipBottom.ChipCore.Market;

namespace ChipBottom.Data.Csv;

public static class UniverseCsv
{
    public static IReadOnlyList<SpotQuote> Read(string path)
    {
        var table = CsvTable.Read(path);
        var quotes = new List<SpotQuote>(table.Count);
        foreach (var row in table)
        {
            var code = StockCode.Normalize(CsvTable.Pick(row, "代码", "code", "symbol"));
            if (code.Length == 0)
                continue;
            quotes.Add(new SpotQuote
            {
                Code = code,
                Name = CsvTable.Pick(row, "名称", "name"),
                Last = CsvTable.Number(CsvTable.Pick(row, "最新价", "收盘价", "收盘", "last", "close")),
                ChangePercent = CsvTable.Number(CsvTable.Pick(row, "涨跌幅", "pct", "change")),
                TurnoverPercent = CsvTable.Number(CsvTable.Pick(row, "换手率", "turnover", "hsl")),
                VolumeRatio = CsvTable.Number(CsvTable.Pick(row, "量比", "lb", "volume_ratio")),
                CircMarketCapYi = CsvTable.Number(CsvTable.Pick(row, "流通市值亿", "流通市值", "mcap", "ltsz")),
                TotalMarketCapYi = CsvTable.Number(CsvTable.Pick(row, "总市值亿", "总市值", "zsz")),
                Change5Percent = CsvTable.Number(CsvTable.Pick(row, "五日涨跌", "5日涨跌%", "zdf_d5")),
            });
        }
        return quotes;
    }
}

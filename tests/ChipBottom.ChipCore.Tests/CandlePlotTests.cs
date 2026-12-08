using ChipBottom.ChipCore.Cyq;
using ChipBottom.Data.Csv;

namespace ChipBottom.ChipCore.Tests;

public class CandlePlotTests
{
    [Fact]
    public void Sample_bars_draw_a_candlestick_png_with_peak_band()
    {
        var bars = KlineCsv.Read(RepoPaths.SampleKline("002388"));
        var cyq = CyqCalculator.Compute(bars);
        Assert.NotNull(cyq);

        var ohlcs = bars.Select(ToOhlc).ToArray();
        var plot = new ScottPlot.Plot();
        var candles = plot.Add.Candlestick(ohlcs);
        candles.Sequential = true;
        candles.RisingColor = ScottPlot.Color.FromHex("#E53935");
        candles.FallingColor = ScottPlot.Color.FromHex("#26A69A");
        plot.Add.VerticalSpan(cyq.PeakLow, cyq.PeakHigh, ScottPlot.Color.FromHex("#F5A524").WithAlpha(0.25));
        plot.Add.HorizontalLine(cyq.Peak, 1.5f, ScottPlot.Color.FromHex("#C2410C"));
        plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.FinancialTickGenerator(
            bars.Select(b => b.Date.ToDateTime(TimeOnly.MinValue)).ToArray());

        var path = Path.Combine(Path.GetTempPath(), "chipbottom-002388-candles.png");
        plot.SavePng(path, 1100, 560);
        var info = new FileInfo(path);
        Assert.True(info.Exists && info.Length > 5_000, $"K线图没有写出来：{path}");
    }

    private static ScottPlot.OHLC ToOhlc(ChipBottom.ChipCore.Market.DailyBar bar)
    {
        double high = Math.Max(bar.High, Math.Max(bar.Open, bar.Close));
        double low = Math.Min(bar.Low, Math.Min(bar.Open, bar.Close));
        return new ScottPlot.OHLC(
            bar.Open,
            high,
            low,
            bar.Close,
            bar.Date.ToDateTime(TimeOnly.MinValue),
            TimeSpan.FromDays(1));
    }
}

using ChipBottom.ChipCore.Cyq;
using ChipBottom.ChipCore.Market;

namespace ChipBottom.App.Charting;

public static class CandleChart
{
    public static ScottPlot.Plottables.CandlestickPlot? Draw(ScottPlot.Plot plot, IReadOnlyList<DailyBar> bars, CyqSnapshot? cyq, bool showPeakBand)
    {
        plot.Clear();
        if (bars.Count == 0)
            return null;

        var ohlcs = new ScottPlot.OHLC[bars.Count];
        var dates = new DateTime[bars.Count];
        for (int i = 0; i < bars.Count; i++)
        {
            var bar = bars[i];
            double high = Math.Max(bar.High, Math.Max(bar.Open, bar.Close));
            double low = Math.Min(bar.Low, Math.Min(bar.Open, bar.Close));
            var date = bar.Date.ToDateTime(TimeOnly.MinValue);
            dates[i] = date;
            ohlcs[i] = new ScottPlot.OHLC(bar.Open, high, low, bar.Close, date, TimeSpan.FromDays(1));
        }

        var candles = plot.Add.Candlestick(ohlcs);
        candles.Sequential = true;
        // A-share color convention: rising red, falling green.
        candles.RisingColor = ScottPlot.Color.FromHex("#E53935");
        candles.FallingColor = ScottPlot.Color.FromHex("#26A69A");

        if (showPeakBand && cyq is not null && cyq.Peak > 0)
        {
            plot.Add.VerticalSpan(cyq.PeakLow, cyq.PeakHigh, ScottPlot.Color.FromHex("#F59E0B").WithAlpha(0.22));
            plot.Add.HorizontalLine(cyq.Peak, 1.4f, ScottPlot.Color.FromHex("#C2410C"));
        }

        plot.Axes.Bottom.TickGenerator = new TradingDayTickGenerator(dates);
        plot.Axes.AutoScale();
        return candles;
    }
}

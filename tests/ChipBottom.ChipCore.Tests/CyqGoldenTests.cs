using System.Text.Json;
using ChipBottom.ChipCore.Cyq;
using ChipBottom.Data.Csv;

namespace ChipBottom.ChipCore.Tests;

public class CyqGoldenTests
{
    // Acceptance bar for the 002388 snapshot. The port is the same sequence of
    // double operations as docs/reference/cyq_core.py; 1e-6 is the documented tolerance.
    private const double Tolerance = 1e-6;

    [Fact]
    public void Snapshot_002388_matches_reference_json()
    {
        var bars = KlineCsv.Read(RepoPaths.SampleKline("002388"));
        Assert.Equal(320, bars.Count);
        Assert.Equal(new DateOnly(2026, 12, 3), bars[^1].Date);
        Assert.Equal(6.18, bars[^1].Close);
        Assert.Equal(25.21, bars[^1].TurnoverPercent);

        var snap = CyqCalculator.Compute(bars);
        Assert.NotNull(snap);
        using var json = JsonDocument.Parse(File.ReadAllText(RepoPaths.GoldenJson));
        var expected = json.RootElement;

        Assert.Equal(210, snap.Bars);
        Assert.Equal(expected.GetProperty("cyq_bars").GetInt32(), snap.Bars);
        Assert.Equal(DateOnly.Parse(expected.GetProperty("cyq_start").GetString()!), snap.Start);
        Assert.Equal(DateOnly.Parse(expected.GetProperty("cyq_end").GetString()!), snap.End);

        Near(expected, "peak", snap.Peak);
        Near(expected, "peak_lo", snap.PeakLow);
        Near(expected, "peak_hi", snap.PeakHigh);
        Near(expected, "peak_conc", snap.PeakConcentration);
        Near(expected, "peak_conc8", snap.PeakConcentration8);
        Near(expected, "px_vs_peak_pct", snap.PriceVsPeakPercent);
        Near(expected, "peak_pos", snap.PeakPosition);
        Near(expected, "overhead", snap.Overhead);
        Near(expected, "low_mass40", snap.LowMass40);
        Near(expected, "mid_mass", snap.MidMass);
        Near(expected, "high_mass40", snap.HighMass40);
        Near(expected, "thin_above", snap.ThinAbove);
        Near(expected, "peak2", snap.Peak2);
        Near(expected, "peak2_conc", snap.Peak2Concentration);
        Near(expected, "peak2_ratio", snap.Peak2Ratio);
        Near(expected, "benefit", snap.Benefit);
        Near(expected, "avg_cost", snap.AverageCost);
        Near(expected, "px_vs_avg_pct", snap.PriceVsAveragePercent);
        Near(expected, "conc90", snap.Conc90);
        Near(expected, "p90_lo", snap.P90Low);
        Near(expected, "p90_hi", snap.P90High);
        Near(expected, "conc70", snap.Conc70);
        Near(expected, "p70_lo", snap.P70Low);
        Near(expected, "p70_hi", snap.P70High);
        Near(expected, "range_lo", snap.RangeLow);
        Near(expected, "range_hi", snap.RangeHigh);
        Near(expected, "px_vs_low_pct", snap.PriceVsLowPercent);
        Near(expected, "px_vs_high_pct", snap.PriceVsHighPercent);
        Near(expected, "ret_5", snap.Return5);
        Near(expected, "ret_10", snap.Return10);
        Near(expected, "ret_20", snap.Return20);
        Near(expected, "avg_turnover", snap.AverageTurnover);
        Near(expected, "mid_range", snap.MidRange);
        Assert.Equal(expected.GetProperty("min_low_i").GetInt32(), snap.IndexOfLow);
        Assert.Equal(expected.GetProperty("max_high_i").GetInt32(), snap.IndexOfHigh);
        Assert.Equal(expected.GetProperty("days_since_low").GetInt32(), snap.DaysSinceLow);
        Assert.Equal(expected.GetProperty("days_since_high").GetInt32(), snap.DaysSinceHigh);

        Assert.Equal(5.17, Math.Round(snap.Peak, 2));
        Assert.Equal(4.91, Math.Round(snap.PeakLow, 2));
        Assert.Equal(5.43, Math.Round(snap.PeakHigh, 2));
        Assert.InRange(snap.PeakConcentration, 0.30, 0.33);
        Assert.InRange(snap.LowMass40, 0.80, 0.90);
        Assert.InRange(snap.PriceVsPeakPercent, 19.0, 20.0);
    }

    [Fact]
    public void Short_or_flat_series_returns_null()
    {
        var bars = KlineCsv.Read(RepoPaths.SampleKline("002388"));
        Assert.Null(CyqCalculator.Compute(bars.Take(19).ToArray()));
        Assert.Null(CyqCalculator.Compute([]));

        var flat = Enumerable.Range(0, 30)
            .Select(i => new ChipBottom.ChipCore.Market.DailyBar(
                new DateOnly(2026, 1, 1).AddDays(i), 5, 5, 5, 5, 1, 2, 1))
            .ToArray();
        Assert.Null(CyqCalculator.Compute(flat));
    }

    private static void Near(JsonElement expected, string key, double actual)
    {
        double want = expected.GetProperty(key).GetDouble();
        double diff = Math.Abs(actual - want);
        Assert.True(diff <= Tolerance, $"{key}: actual {actual:R} expected {want:R} diff {diff:R}");
    }
}

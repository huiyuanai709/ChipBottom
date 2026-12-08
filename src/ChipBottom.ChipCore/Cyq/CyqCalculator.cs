using ChipBottom.ChipCore.Market;

namespace ChipBottom.ChipCore.Cyq;

/// <summary>
/// East Money CYQ (筹码分布) from daily bars.
/// Port of docs/reference/cyq_core.py, itself a port of akshare's CYQCalculator:
/// last 210 bars, 150 price bins, per-bar turnover decay, triangular intraday fill.
/// </summary>
public static class CyqCalculator
{
    public const int Factor = 150;
    public const int MaxBars = 210;
    public const int MinBars = 20;

    public static CyqSnapshot? Compute(IReadOnlyList<DailyBar> bars, int nBars = MaxBars)
    {
        if (bars is null || bars.Count == 0 || nBars < MinBars)
            return null;

        int take = Math.Min(nBars, bars.Count);
        int offset = bars.Count - take;
        var kept = new List<DailyBar>(take);
        for (int i = offset; i < bars.Count; i++)
        {
            var bar = bars[i];
            if (IsFinite(bar.Open) && IsFinite(bar.Close) && IsFinite(bar.High)
                && IsFinite(bar.Low) && IsFinite(bar.TurnoverPercent))
            {
                kept.Add(bar);
            }
        }

        if (kept.Count < MinBars)
            return null;

        int n = kept.Count;
        double maxPrice = double.NegativeInfinity;
        double minPrice = double.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            if (kept[i].High > maxPrice)
                maxPrice = kept[i].High;
            if (kept[i].Low < minPrice)
                minPrice = kept[i].Low;
        }

        if (!IsFinite(maxPrice) || !IsFinite(minPrice) || maxPrice <= minPrice)
            return null;

        double accuracy = Math.Max(0.01, (maxPrice - minPrice) / (Factor - 1));
        var yrange = new double[Factor];
        var xdata = new double[Factor];
        for (int j = 0; j < Factor; j++)
            yrange[j] = minPrice + accuracy * j;

        for (int i = 0; i < n; i++)
        {
            double open = kept[i].Open;
            double close = kept[i].Close;
            double high = kept[i].High;
            double low = kept[i].Low;
            double turnover = Math.Min(1.0, Math.Max(0.0, kept[i].TurnoverPercent / 100.0));
            double avg = (open + close + high + low) / 4.0;
            double keep = 1.0 - turnover;
            for (int j = 0; j < Factor; j++)
                xdata[j] *= keep;

            if (high <= low || Math.Abs(high - low) < 1e-12)
            {
                int g = ClampBin(Math.Floor((avg - minPrice) / accuracy));
                xdata[g] += (Factor - 1) * turnover / 2.0;
                continue;
            }

            int highBin = ClampBin(Math.Floor((high - minPrice) / accuracy));
            int lowBin = ClampBin(Math.Ceiling((low - minPrice) / accuracy));
            if (lowBin > highBin)
                (lowBin, highBin) = (highBin, lowBin);

            double triangle = 2.0 / (high - low);
            for (int j = lowBin; j <= highBin; j++)
            {
                double cur = minPrice + accuracy * j;
                if (cur <= avg)
                {
                    double denom = avg - low;
                    if (Math.Abs(denom) < 1e-8)
                        xdata[j] += triangle * turnover;
                    else
                        xdata[j] += (cur - low) / denom * triangle * turnover;
                }
                else
                {
                    double denom = high - avg;
                    if (Math.Abs(denom) < 1e-8)
                        xdata[j] += triangle * turnover;
                    else
                        xdata[j] += (high - cur) / denom * triangle * turnover;
                }
            }
        }

        double total = 0;
        for (int j = 0; j < Factor; j++)
            total += xdata[j];
        if (total <= 0)
            return null;

        var dist = new double[Factor];
        for (int j = 0; j < Factor; j++)
            dist[j] = xdata[j] / total;

        double px = kept[n - 1].Close;
        double benefit = SumWhere(dist, yrange, price => price <= px);

        var cdf = new double[Factor];
        double running = 0;
        for (int j = 0; j < Factor; j++)
        {
            running += dist[j];
            cdf[j] = running;
        }

        double CostAt(double q)
        {
            int idx = LowerBound(cdf, q);
            if (idx < 0)
                idx = 0;
            if (idx > Factor - 1)
                idx = Factor - 1;
            return yrange[idx];
        }

        (double Lo, double Hi, double Conc) PercentChips(double pct)
        {
            double lo = CostAt((1.0 - pct) / 2.0);
            double hi = CostAt((1.0 + pct) / 2.0);
            double conc = lo + hi == 0 ? 0 : (hi - lo) / (lo + hi);
            return (lo, hi, conc);
        }

        var p90 = PercentChips(0.9);
        var p70 = PercentChips(0.7);
        double avgCost = CostAt(0.5);

        int peakIndex = ArgMax(dist);
        double peak = yrange[peakIndex];
        double peakLo = peak * 0.95;
        double peakHi = peak * 1.05;
        double peakConc = SumWhere(dist, yrange, price => price >= peakLo && price <= peakHi);
        double peakConc8 = SumWhere(dist, yrange, price => price >= peak * 0.92 && price <= peak * 1.08);

        double span = maxPrice - minPrice;
        double lowCut = minPrice + 0.4 * span;
        double midCut = minPrice + 0.6 * span;
        double topCut = minPrice + 0.8 * span;
        double lowMass = SumWhere(dist, yrange, price => price <= lowCut);
        double midMass = SumWhere(dist, yrange, price => price > lowCut && price < midCut);
        double highMass = SumWhere(dist, yrange, price => price >= midCut);
        double overhead = SumWhere(dist, yrange, price => price >= topCut);
        double thinAbove = SumWhere(dist, yrange, price => price > px * 1.01 && price <= px * 1.12);

        var dist2 = (double[])dist.Clone();
        double muteLo = peak * 0.92;
        double muteHi = peak * 1.08;
        for (int j = 0; j < Factor; j++)
        {
            if (yrange[j] >= muteLo && yrange[j] <= muteHi)
                dist2[j] = 0;
        }

        int peak2Index = ArgMax(dist2);
        double peak2 = yrange[peak2Index];
        double peak2Conc = SumWhere(dist, yrange, price => price >= peak2 * 0.95 && price <= peak2 * 1.05);
        double peak2Ratio = peakConc > 0 ? peak2Conc / peakConc : double.NaN;

        int minLowIndex = 0;
        int maxHighIndex = 0;
        for (int i = 1; i < n; i++)
        {
            if (kept[i].Low < kept[minLowIndex].Low)
                minLowIndex = i;
            if (kept[i].High > kept[maxHighIndex].High)
                maxHighIndex = i;
        }

        double rangeLow = kept[minLowIndex].Low;
        double rangeHigh = kept[maxHighIndex].High;
        double turnSum = 0;
        for (int i = 0; i < n; i++)
            turnSum += kept[i].TurnoverPercent;

        double ReturnOver(int k)
        {
            if (n > k && kept[n - 1 - k].Close != 0)
                return (px / kept[n - 1 - k].Close - 1.0) * 100.0;
            return double.NaN;
        }

        return new CyqSnapshot
        {
            Bars = n,
            Start = kept[0].Date,
            End = kept[n - 1].Date,
            RangeLow = rangeLow,
            RangeHigh = rangeHigh,
            Peak = peak,
            PeakLow = peakLo,
            PeakHigh = peakHi,
            PeakConcentration = peakConc,
            PeakConcentration8 = peakConc8,
            PriceVsPeakPercent = peak == 0 ? double.NaN : (px / peak - 1.0) * 100.0,
            PeakPosition = (peak - minPrice) / span,
            Overhead = overhead,
            LowMass40 = lowMass,
            MidMass = midMass,
            HighMass40 = highMass,
            ThinAbove = thinAbove,
            Peak2 = peak2,
            Peak2Concentration = peak2Conc,
            Peak2Ratio = peak2Ratio,
            Benefit = benefit,
            AverageCost = avgCost,
            PriceVsAveragePercent = avgCost == 0 ? double.NaN : (px / avgCost - 1.0) * 100.0,
            Conc90 = p90.Conc,
            P90Low = p90.Lo,
            P90High = p90.Hi,
            Conc70 = p70.Conc,
            P70Low = p70.Lo,
            P70High = p70.Hi,
            IndexOfLow = minLowIndex,
            IndexOfHigh = maxHighIndex,
            DaysSinceLow = n - 1 - minLowIndex,
            DaysSinceHigh = n - 1 - maxHighIndex,
            PriceVsLowPercent = rangeLow == 0 ? double.NaN : (px / rangeLow - 1.0) * 100.0,
            PriceVsHighPercent = rangeHigh == 0 ? double.NaN : (px / rangeHigh - 1.0) * 100.0,
            Return5 = ReturnOver(5),
            Return10 = ReturnOver(10),
            Return20 = ReturnOver(20),
            AverageTurnover = turnSum / n,
            MidRange = (minPrice + maxPrice) / 2.0,
            Close = px,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            Accuracy = accuracy,
            Prices = yrange,
            Mass = dist,
        };
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static int ClampBin(double bin)
    {
        if (double.IsNaN(bin) || bin <= 0)
            return 0;
        if (bin >= Factor - 1)
            return Factor - 1;
        return (int)bin;
    }

    private static int ArgMax(double[] values)
    {
        int index = 0;
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] > values[index])
                index = i;
        }
        return index;
    }

    private static double SumWhere(double[] dist, double[] prices, Func<double, bool> predicate)
    {
        double sum = 0;
        for (int i = 0; i < dist.Length; i++)
        {
            if (predicate(prices[i]))
                sum += dist[i];
        }
        return sum;
    }

    /// <summary>First index with cdf[i] &gt;= q. Returns cdf.Length when every entry is smaller.</summary>
    private static int LowerBound(double[] cdf, double q)
    {
        int lo = 0;
        int hi = cdf.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (cdf[mid] < q)
                lo = mid + 1;
            else
                hi = mid;
        }
        return lo;
    }
}

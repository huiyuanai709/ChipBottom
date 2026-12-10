using ChipBottom.ChipCore.Cyq;
using ChipBottom.ChipCore.Market;

namespace ChipBottom.ChipCore.Screen;

public static class BottomChipScreen
{
    public static ScreenEvaluation Evaluate(SpotQuote quote, IReadOnlyList<DailyBar>? bars, TightRuleOptions? rules = null)
    {
        rules ??= TightRuleOptions.CreateDefault();
        var code = StockCode.Normalize(quote.Code);
        var name = quote.Name ?? "";
        if (bars is null || bars.Count == 0)
            return ScreenEvaluation.Unavailable(code, name, "缺少K线");

        var cyq = CyqCalculator.Compute(bars);
        if (cyq is null)
            return ScreenEvaluation.Unavailable(code, name, "有效K线不足");

        var window = Measure60(bars);
        var limits = CountLimitUps(bars, StockCode.LimitPercent(code, name));
        double barClose = bars[^1].Close;
        double close = quote.Last is double spot && spot > 0 && double.IsFinite(spot) ? spot : barClose;
        double today = quote.ChangePercent ?? limits.TodayPercent;
        double ret5 = quote.Change5Percent ?? cyq.Return5;
        double? turnover = quote.TurnoverPercent ?? (double.IsFinite(bars[^1].TurnoverPercent) ? bars[^1].TurnoverPercent : null);
        string band = LaunchBand.Classify(cyq.PriceVsPeakPercent, ret5, today, limits.Streak, limits.Count10);
        bool pcb = StockCode.IsPcb(code, name);

        var reasons = new List<string>();
        void Fail(string reason) => reasons.Add(reason);

        if (rules.ExcludeSt && StockCode.IsStOrDelisting(name))
            Fail("名称含ST或退");
        if (rules.UseBoard && !StockCode.IsScreenBoard(code))
            Fail("板块不在范围内");
        if (rules.ExcludeStarBoard && StockCode.IsStarBoard(code))
            Fail("科创板不在本预设");
        if (rules.UseMcap)
        {
            if (quote.CircMarketCapYi is not double mcap || !double.IsFinite(mcap))
                Fail("缺少流通市值");
            else if (mcap < rules.McapMinYi || mcap > rules.McapMaxYi)
                Fail("市值超界");
        }
        if (rules.UseMinPrice && !(close >= rules.MinPrice))
            Fail("收盘价过低");
        if (rules.UseMaxPrice && !(close <= rules.MaxPrice))
            Fail("现价高于上限");
        if (rules.UsePeakPos && !(cyq.PeakPosition <= rules.PeakPosMax))
            Fail("主峰不在底部");
        if (rules.UseLowMass40 && !(cyq.LowMass40 >= rules.LowMass40Min))
            Fail("低位堆量不足");
        if (rules.UseHighMass40 && !(cyq.HighMass40 <= rules.HighMass40Max))
            Fail("高位套牢偏多");
        if (rules.UseOverhead && !(cyq.Overhead <= rules.OverheadMax))
            Fail("顶部筹码偏多");
        if (rules.UsePeakConc && !(cyq.PeakConcentration >= rules.PeakConcMin))
            Fail("主峰不够集中");
        if (rules.UseConc90 && !(cyq.Conc90 <= rules.Conc90Max))
            Fail("90集中度偏散");
        if (rules.UsePriceVsPeak && !(cyq.PriceVsPeakPercent >= rules.PriceVsPeakMin && cyq.PriceVsPeakPercent <= rules.PriceVsPeakMax))
            Fail("现价距主峰超出范围");
        if (rules.UsePriceVsHigh && !(cyq.PriceVsHighPercent <= rules.PriceVsHighMax))
            Fail("已靠近阶段高点");
        if (rules.UseRange60 && !(window.Range60 >= rules.Range60Min))
            Fail("60日振幅不足");
        if (rules.UseDaysSinceLow60 && window.DaysSinceLow > rules.DaysSinceLow60Max)
            Fail("离开60日低点过久");
        if (rules.UseBounce60 && !(window.PriceVsLowPercent <= rules.Bounce60Max))
            Fail("距60日低点涨幅过大");
        if (rules.UseLaunchBand && band is not ("启动前" or "刚启动"))
            Fail("状态不是启动前或刚启动");
        if (rules.PrelaunchOnly && band != "启动前")
            Fail("只要启动前");
        if (rules.UseLimitUp && (limits.Count10 > rules.LimitUpCountMax || limits.Streak >= 3))
            Fail("近10日涨停过多");
        if (rules.UseSecondPeak && cyq.Peak2Ratio >= 0.55 && cyq.RangeHigh > cyq.RangeLow)
        {
            double secondPos = (cyq.Peak2 - cyq.RangeLow) / (cyq.RangeHigh - cyq.RangeLow);
            if (secondPos > 0.55)
                Fail("存在高位第二峰");
        }

        var (score, notes, annotations) = Score(
            cyq, band, turnover, quote.VolumeRatio, quote.CircMarketCapYi, pcb, rules);

        return new ScreenEvaluation
        {
            Code = code,
            Name = name,
            Board = StockCode.BoardLabel(code),
            HasChip = true,
            Close = close,
            StoredPeak = cyq.Peak,
            StoredVsPeak = cyq.PriceVsPeakPercent,
            StoredPeakPos = cyq.PeakPosition,
            StoredLowMass = cyq.LowMass40,
            StoredConc90 = cyq.Conc90,
            TurnoverPercent = turnover,
            VolumeRatio = quote.VolumeRatio,
            CircMarketCapYi = quote.CircMarketCapYi,
            Band = band,
            PassTight = reasons.Count == 0,
            FailReasons = reasons,
            Score = score,
            ScoreNotes = notes,
            Annotations = annotations,
            IsPcb = pcb,
            Cyq = cyq,
            Low60 = window.Low,
            High60 = window.High,
            DaysSinceLow60 = window.DaysSinceLow,
            PriceVsLow60Percent = window.PriceVsLowPercent,
            Range60 = window.Range60,
            LimitUpCount10 = limits.Count10,
            LimitUpStreak = limits.Streak,
        };
    }

    private static (double Score, List<string> Notes, List<string> Annotations) Score(
        CyqSnapshot cyq,
        string band,
        double? turnover,
        double? volumeRatio,
        double? mcapYi,
        bool pcb,
        TightRuleOptions rules)
    {
        double score = 0;
        var why = new List<string>();
        var notes = new List<string>();

        if (IsFinite(cyq.PeakPosition))
        {
            if (cyq.PeakPosition <= 0.30)
            {
                score += 2.0;
                why.Add($"主峰低位{cyq.PeakPosition:0.00}");
            }
            else if (cyq.PeakPosition <= 0.45)
            {
                score += 1.2;
                why.Add($"主峰偏下{cyq.PeakPosition:0.00}");
            }
            else if (cyq.PeakPosition > 0.55)
            {
                score -= 1.5;
                why.Add($"主峰偏高{cyq.PeakPosition:0.00}");
            }
        }

        if (IsFinite(cyq.LowMass40))
        {
            if (cyq.LowMass40 >= 0.70)
            {
                score += 2.0;
                why.Add($"低位堆量{cyq.LowMass40:0%}");
            }
            else if (cyq.LowMass40 >= 0.55)
            {
                score += 1.2;
                why.Add($"低位堆量{cyq.LowMass40:0%}");
            }
        }

        if (IsFinite(cyq.Overhead) && IsFinite(cyq.HighMass40))
        {
            if (cyq.Overhead <= 0.03 && cyq.HighMass40 <= 0.08)
            {
                score += 1.5;
                why.Add($"高位套牢仅{cyq.HighMass40:0.0%}");
            }
            else if (cyq.HighMass40 <= 0.20)
            {
                score += 0.8;
                why.Add($"高位套牢{cyq.HighMass40:0.0%}");
            }
            else
            {
                score -= 1.2;
                why.Add($"高位套牢偏多{cyq.HighMass40:0.0%}");
            }
        }

        if (IsFinite(cyq.PeakConcentration))
        {
            if (cyq.PeakConcentration >= 0.30)
            {
                score += 1.5;
                why.Add($"主峰集中{cyq.PeakConcentration:0%}");
            }
            else if (cyq.PeakConcentration >= 0.22)
            {
                score += 1.0;
                why.Add($"主峰集中{cyq.PeakConcentration:0%}");
            }
        }

        if (IsFinite(cyq.Conc90))
        {
            if (cyq.Conc90 <= 0.18)
            {
                score += 1.0;
                why.Add($"90集中度{cyq.Conc90:0.000}");
            }
            else if (cyq.Conc90 <= 0.25)
            {
                score += 0.6;
                why.Add($"90集中度{cyq.Conc90:0.000}");
            }
            else if (cyq.Conc90 > 0.32)
            {
                score -= 0.6;
                why.Add($"筹码偏散{cyq.Conc90:0.000}");
            }
        }

        if (IsFinite(cyq.PriceVsPeakPercent))
        {
            double pxp = cyq.PriceVsPeakPercent;
            if (pxp >= 0 && pxp <= 12)
            {
                score += 2.0;
                why.Add($"价距峰{pxp:+0.0}%在峰上");
            }
            else if (pxp >= -5 && pxp < 0)
            {
                score += 1.2;
                why.Add($"价距峰{pxp:+0.0}%贴峰");
            }
            else if (pxp > 12 && pxp <= 20)
            {
                score += 1.0;
                why.Add($"价距峰{pxp:+0.0}%刚离开峰");
            }
            else if (pxp > 20 && pxp <= 22)
            {
                score += 0.6;
                why.Add($"价距峰{pxp:+0.0}%略离开");
            }
            else if (pxp > 22 && pxp <= 35)
            {
                score -= 0.8;
                why.Add($"已离开主峰{pxp:+0.0}%");
            }
            else if (pxp > 35)
            {
                score -= 2.0;
                why.Add($"大幅脱离主峰{pxp:+0.0}%");
            }
            else if (pxp < -10)
            {
                score -= 1.5;
                why.Add($"跌破主峰{pxp:+0.0}%");
            }
        }

        if (IsFinite(cyq.PriceVsHighPercent) && cyq.PriceVsHighPercent <= -25)
        {
            score += 0.8;
            why.Add($"距阶段高点{cyq.PriceVsHighPercent:0}%");
        }

        if (band == "启动前")
        {
            score += 2.0;
            why.Add("启动前");
        }
        else if (band == "刚启动")
        {
            score += 0.4;
            why.Add("刚启动");
        }
        else if (band is "已离开底部" or "已离开底部一段")
        {
            score -= 1.0;
            why.Add(band);
        }

        if (rules.AnnotateHotTurnover)
        {
            if (turnover is double hsl && IsFinite(hsl) && hsl >= 15)
            {
                score -= 0.5;
                why.Add($"今日换手偏高{hsl:0.0}%只看缩量");
                notes.Add("换手偏高，只看缩量、不追");
            }
            if (volumeRatio is double lb && IsFinite(lb) && lb > 10)
            {
                score -= 0.5;
                why.Add($"量比{lb:0.0}>10只看缩量");
                notes.Add("量比>10，只看缩量、不追");
            }
        }

        if (rules.DowngradeLargeCapPcb && pcb)
        {
            if (mcapYi is double mcap && IsFinite(mcap) && mcap >= 200)
            {
                score -= 1.5;
                why.Add("大市值硬件/PCB降权");
                notes.Add("大市值PCB降权");
            }
            else
            {
                score -= 0.4;
                why.Add("PCB相关降权");
                notes.Add("PCB相关降权");
            }
        }

        return (score, why, notes);
    }

    private readonly record struct SixtyDayWindow(double Low, double High, int DaysSinceLow, double PriceVsLowPercent, double Range60);

    private static SixtyDayWindow Measure60(IReadOnlyList<DailyBar> bars)
    {
        int count = Math.Min(60, bars.Count);
        int start = bars.Count - count;
        int minI = -1;
        int maxI = -1;
        for (int i = 0; i < count; i++)
        {
            var bar = bars[start + i];
            if (double.IsFinite(bar.Low) && (minI < 0 || bar.Low < bars[start + minI].Low))
                minI = i;
            if (double.IsFinite(bar.High) && (maxI < 0 || bar.High > bars[start + maxI].High))
                maxI = i;
        }

        if (minI < 0 || maxI < 0)
            return new SixtyDayWindow(double.NaN, double.NaN, count, double.NaN, double.NaN);

        double low = bars[start + minI].Low;
        double high = bars[start + maxI].High;
        double close = bars[^1].Close;
        double vsLow = low == 0 ? double.NaN : (close / low - 1.0) * 100.0;
        double range = low > 0 ? (high - low) / low : double.NaN;
        return new SixtyDayWindow(low, high, count - 1 - minI, vsLow, range);
    }

    private readonly record struct LimitUps(int Count10, int Streak, double TodayPercent);

    private static LimitUps CountLimitUps(IReadOnlyList<DailyBar> bars, double limitPercent)
    {
        int n = bars.Count;
        if (n < 2)
            return new LimitUps(0, 0, double.NaN);

        var hit = new bool[n];
        double today = double.NaN;
        for (int i = 1; i < n; i++)
        {
            double prev = bars[i - 1].Close;
            double close = bars[i].Close;
            if (!double.IsFinite(prev) || prev == 0 || !double.IsFinite(close))
                continue;
            double pct = (close / prev - 1.0) * 100.0;
            if (i == n - 1)
                today = pct;
            bool limit = pct >= limitPercent - 0.51
                || (Math.Abs(bars[i].High - close) < 1e-8 && pct >= limitPercent - 1.0);
            hit[i] = limit;
        }

        int count = 0;
        for (int i = Math.Max(0, n - 10); i < n; i++)
        {
            if (hit[i])
                count++;
        }

        int streak = 0;
        for (int i = n - 1; i >= 0; i--)
        {
            if (!hit[i])
                break;
            streak++;
        }

        return new LimitUps(count, streak, today);
    }

    private static bool IsFinite(double value) => double.IsFinite(value);
}

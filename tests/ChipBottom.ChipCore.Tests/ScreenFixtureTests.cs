using ChipBottom.ChipCore.Market;
using ChipBottom.ChipCore.Screen;
using ChipBottom.Data.Csv;
using ChipBottom.Data.Local;

namespace ChipBottom.ChipCore.Tests;

public class ScreenFixtureTests
{
    [Fact]
    public void Local_universe_splits_pass_and_fail()
    {
        var store = new LocalMarketStore(Path.Combine(RepoPaths.Root, "samples"));
        var quotes = store.ReadUniverse().ToDictionary(q => q.Code);
        var rows = quotes.Values
            .Select(q => BottomChipScreen.Evaluate(q, store.ReadBars(q.Code)))
            .ToDictionary(r => r.Code);

        var xinya = rows["002388"];
        Assert.False(xinya.PassTight);
        Assert.Equal("刚启动", xinya.Band);
        Assert.Contains("只要启动前", xinya.FailReasons);
        Assert.Equal("新亚制程", xinya.Name);
        Assert.Contains(xinya.Annotations, a => a.Contains("只看缩量", StringComparison.Ordinal));
        Assert.DoesNotContain(xinya.Annotations, a => a.Contains("量比", StringComparison.Ordinal));
        Assert.False(xinya.IsPcb);
        Assert.Equal(2, xinya.LimitUpCount10);
        Assert.Equal(2, xinya.LimitUpStreak);
        Assert.Equal(4, xinya.DaysSinceLow60);
        Assert.InRange(xinya.PriceVsLow60Percent, 39.0, 40.5);
        Assert.True(xinya.Range60 >= 0.60);
        Assert.True((xinya.High60 - xinya.Low60) / xinya.High60 < 0.60);

        var calm = rows["609001"];
        Assert.True(calm.PassTight);
        Assert.Equal("启动前", calm.Band);
        Assert.Empty(calm.Annotations);

        var pcb = rows["609003"];
        Assert.False(pcb.PassTight);
        Assert.Equal("刚启动", pcb.Band);
        Assert.True(pcb.IsPcb);
        Assert.Contains(pcb.Annotations, a => a.Contains("大市值PCB降权", StringComparison.Ordinal));
        Assert.Contains(pcb.Annotations, a => a.Contains("量比>10", StringComparison.Ordinal));
        Assert.Contains(pcb.Annotations, a => a.Contains("换手偏高", StringComparison.Ordinal));
        Assert.Equal(2.0, xinya.Score - pcb.Score, 9);

        var trend = rows["609002"];
        Assert.False(trend.PassTight);
        Assert.Contains("主峰不在底部", trend.FailReasons);
        Assert.Contains("低位堆量不足", trend.FailReasons);
    }

    [Fact]
    public void St_name_and_mcap_outside_habit_do_not_pass()
    {
        var bars = KlineCsv.Read(RepoPaths.SampleKline("002388"));
        var st = BottomChipScreen.Evaluate(new SpotQuote
        {
            Code = "002388",
            Name = "*ST新亚",
            CircMarketCapYi = 31.28,
            TurnoverPercent = 25.21,
            ChangePercent = 9.96,
            VolumeRatio = 1.97,
        }, bars);
        Assert.False(st.PassTight);
        Assert.Contains("名称含ST或退", st.FailReasons);

        var huge = BottomChipScreen.Evaluate(new SpotQuote
        {
            Code = "002388",
            Name = "新亚制程",
            CircMarketCapYi = 900,
            TurnoverPercent = 25.21,
            ChangePercent = 9.96,
            VolumeRatio = 1.97,
        }, bars);
        Assert.False(huge.PassTight);
        Assert.Contains("市值超界", huge.FailReasons);
    }

    [Theory]
    [InlineData("002463", "普通名称", true)]
    [InlineData("609003", "合成覆铜对照", true)]
    [InlineData("002388", "新亚制程", false)]
    [InlineData("600519", "贵州茅台", false)]
    public void Pcb_directory_matches_reference_rules(string code, string name, bool pcb)
    {
        Assert.Equal(pcb, StockCode.IsPcb(code, name));
    }

    [Theory]
    [InlineData("002388", "sz002388")]
    [InlineData("sh600519", "sh600519")]
    [InlineData("688256", "sh688256")]
    [InlineData("830001", "bj830001")]
    [InlineData("920001", "bj920001")]
    public void Tencent_symbol_prefixes(string code, string symbol)
    {
        Assert.Equal(symbol, StockCode.ToTencentSymbol(code));
    }
}

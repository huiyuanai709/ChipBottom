using ChipBottom.ChipCore.Market;
using ChipBottom.ChipCore.Screen;
using ChipBottom.Data.Csv;
using ChipBottom.Data.Sqlite;

namespace ChipBottom.ChipCore.Tests;

public class PresetAndCacheTests
{
    [Fact]
    public void Prelaunch_name_passes_and_star_or_expensive_names_do_not()
    {
        var bars = KlineCsv.Read(RepoPaths.SampleKline("609001"));
        var calm = BottomChipScreen.Evaluate(new SpotQuote
        {
            Code = "609001",
            Name = "洗出对照",
            Last = 4.96,
            CircMarketCapYi = 48,
            TurnoverPercent = 2.8,
            VolumeRatio = 0.9,
        }, bars);
        Assert.Equal("启动前", calm.Band);
        Assert.Equal("沪市主板", calm.Board);
        Assert.True(calm.PassTight);

        var star = BottomChipScreen.Evaluate(new SpotQuote
        {
            Code = "688111",
            Name = "科创对照",
            Last = 4.96,
            CircMarketCapYi = 48,
            TurnoverPercent = 2.8,
            VolumeRatio = 0.9,
        }, bars);
        Assert.False(star.PassTight);
        Assert.Equal("科创板", star.Board);
        Assert.Contains("科创板不在本预设", star.FailReasons);

        var expensive = BottomChipScreen.Evaluate(new SpotQuote
        {
            Code = "609001",
            Name = "洗出对照",
            Last = 16,
            CircMarketCapYi = 48,
            TurnoverPercent = 2.8,
            VolumeRatio = 0.9,
        }, bars);
        Assert.False(expensive.PassTight);
        Assert.Contains("现价高于上限", expensive.FailReasons);
    }

    [Fact]
    public void Second_load_reuses_sqlite_bars_and_only_merges_new_days()
    {
        var path = Path.Combine(Path.GetTempPath(), "chip-db-" + Guid.NewGuid().ToString("N") + ".db");
        var older = new DailyBar(new DateOnly(2026, 12, 1), 5, 5.2, 4.8, 5.1, 1, 2, 3);
        var today = new DailyBar(new DateOnly(2026, 12, 10), 6, 6.2, 5.8, 6.0, 1, 2, 3);
        var todayRevised = today with { Close = 6.4 };
        var next = new DailyBar(new DateOnly(2026, 12, 11), 6.4, 6.6, 6.2, 6.5, 1, 2, 3);

        using (var db = new MarketDatabase(path))
        {
            Assert.Equal(BarHistory.FullFetch, BarHistory.FetchLength(db.GetBars("002388").Count));
            db.UpsertBars("002388", [older, today]);
            Assert.Equal(BarHistory.IncrementalFetch, BarHistory.FetchLength(db.GetBars("002388").Count));
        }

        using (var db = new MarketDatabase(path))
        {
            var stored = db.GetBars("002388");
            Assert.Equal(2, stored.Count);
            Assert.Equal(6.0, stored[^1].Close);
            var merged = BarHistory.Merge(stored, [todayRevised, next]);
            db.UpsertBars("002388", [todayRevised, next]);
            var again = db.GetBars("002388");
            Assert.Equal(merged.Select(bar => bar.Date), again.Select(bar => bar.Date));
            Assert.Equal(6.4, again.Single(bar => bar.Date == today.Date).Close);
            Assert.Equal(5.1, again[0].Close);
            Assert.Equal(3, again.Count);
        }

        File.Delete(path);
    }
}

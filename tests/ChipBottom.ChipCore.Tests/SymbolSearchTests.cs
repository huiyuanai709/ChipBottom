using ChipBottom.ChipCore.Market;
using ChipBottom.Data.Local;

namespace ChipBottom.ChipCore.Tests;

public class SymbolSearchTests
{
    private static IReadOnlyList<SymbolRecord> SampleBook() =>
    [
        SymbolRecord.Create("002388", "新亚制程"),
        SymbolRecord.Create("600519", "贵州茅台"),
        SymbolRecord.Create("609001", "洗出对照"),
        SymbolRecord.Create("609003", "合成覆铜对照"),
    ];

    [Fact]
    public void Exact_code_ranks_first()
    {
        var hits = SymbolSearch.Search(SampleBook(), "002388", 5);
        Assert.Equal("002388", hits[0].Code);
        Assert.Equal("新亚制程", hits[0].Name);
    }

    [Fact]
    public void Name_substring_finds_xinya()
    {
        var hits = SymbolSearch.Search(SampleBook(), "新亚", 5);
        Assert.Equal("002388", Assert.Single(hits).Code);
    }

    [Fact]
    public void Full_pinyin_prefix_matches_xinya()
    {
        var record = SymbolRecord.Create("002388", "新亚制程");
        Assert.StartsWith("xinya", record.Pinyin, StringComparison.Ordinal);
        var hits = SymbolSearch.Search(SampleBook(), "xinya", 5);
        Assert.Equal("002388", Assert.Single(hits).Code);
    }

    [Fact]
    public void Initials_match_xy_and_not_other_names()
    {
        var record = SymbolRecord.Create("002388", "新亚制程");
        Assert.Equal("xyzc", record.Initials);
        var hits = SymbolSearch.Search(SampleBook(), "xy", 5);
        Assert.Equal("002388", Assert.Single(hits).Code);

        var maotai = SymbolRecord.Create("600519", "贵州茅台");
        Assert.Equal("gzmt", maotai.Initials);
        Assert.Equal("600519", SymbolSearch.Search(SampleBook(), "gzmt", 5)[0].Code);
        Assert.Equal("600519", SymbolSearch.Search(SampleBook(), "maotai", 5)[0].Code);
    }

    [Fact]
    public void ResolveCode_accepts_code_label_or_pinyin()
    {
        var book = SampleBook();
        Assert.Equal("002388", SymbolSearch.ResolveCode("002388 新亚制程", book));
        Assert.Equal("002388", SymbolSearch.ResolveCode("xinya", book));
        Assert.Equal("609001", SymbolSearch.ResolveCode("洗出", book));
        Assert.Equal("999999", SymbolSearch.ResolveCode("999999", book));
    }

    [Fact]
    public void Sample_universe_is_searchable_offline()
    {
        var index = SymbolCatalog.Load(Path.Combine(RepoPaths.Root, "samples"), Path.Combine(RepoPaths.Root, "samples"), null);
        Assert.Contains(index, item => item.Code == "002388" && item.Name == "新亚制程");
        Assert.Equal("002388", SymbolSearch.Search(index, "xy", 5)[0].Code);
        Assert.Equal("609003", SymbolSearch.Search(index, "覆铜", 5)[0].Code);
    }
}

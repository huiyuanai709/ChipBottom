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

    [Fact]
    public void Hudian_queries_resolve_to_002463_and_local_universe_overrides()
    {
        var root = Path.Combine(Path.GetTempPath(), "chip-catalog-" + Guid.NewGuid().ToString("N"));
        var cache = Path.Combine(root, "cache");
        var data = Path.Combine(root, "data");
        Directory.CreateDirectory(data);
        SymbolCatalog.MergeIntoCache(cache,
        [
            new ChipBottom.ChipCore.Market.SpotQuote { Code = "002463", Name = "沪电股份" },
            new ChipBottom.ChipCore.Market.SpotQuote { Code = "600027", Name = "华电国际" },
            new ChipBottom.ChipCore.Market.SpotQuote { Code = "600519", Name = "贵州茅台" },
        ]);
        File.WriteAllText(Path.Combine(data, "universe.csv"), "代码,名称\n600519,茅台覆盖\n", System.Text.Encoding.UTF8);

        var index = SymbolCatalog.Load(data, null, cache);
        Assert.Equal("002463", SymbolSearch.ResolveCode("002463", index));
        Assert.Equal("002463", SymbolSearch.ResolveCode("沪电", index));
        Assert.Equal("002463", SymbolSearch.ResolveCode("沪电股份", index));
        Assert.Equal("002463", SymbolSearch.ResolveCode("hudian", index));
        Assert.Equal("002463", SymbolSearch.ResolveCode("hd", index));
        Assert.Contains(index, item => item.Code == "002463" && item.ShortInitials == "hd" && item.ShortPinyin == "hudian");
        Assert.Equal("茅台覆盖", index.Single(item => item.Code == "600519").Name);
    }
}

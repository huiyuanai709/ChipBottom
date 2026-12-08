using ChipBottom.ChipCore.Market;
using ChipBottom.Data.Csv;

namespace ChipBottom.Data.Local;

public sealed class LocalMarketStore
{
    public LocalMarketStore(string root, string? cacheDirectory = null)
    {
        Root = root;
        CacheDirectory = cacheDirectory;
    }

    public string Root { get; }
    public string? CacheDirectory { get; }
    public string KlineDirectory => Path.Combine(Root, "klines");
    public string UniversePath => Path.Combine(Root, "universe.csv");

    public IReadOnlyList<SpotQuote> ReadUniverse()
    {
        if (!File.Exists(UniversePath))
            return [];
        return UniverseCsv.Read(UniversePath);
    }

    public IReadOnlyList<string> ListKlineCodes()
    {
        if (!Directory.Exists(KlineDirectory))
            return [];
        return Directory.EnumerateFiles(KlineDirectory, "*.csv")
            .Select(path => StockCode.Normalize(Path.GetFileNameWithoutExtension(path)))
            .Where(code => code.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToArray();
    }

    public string? ResolveKlinePath(string code)
    {
        var normalized = StockCode.Normalize(code);
        foreach (var dir in SearchDirectories())
        {
            if (!Directory.Exists(dir))
                continue;
            var symbol = StockCode.ToTencentSymbol(normalized);
            foreach (var name in new[] { normalized + ".csv", symbol + ".csv" })
            {
                var direct = Path.Combine(dir, name);
                if (File.Exists(direct))
                    return direct;
            }

            foreach (var file in Directory.EnumerateFiles(dir, "*.csv"))
            {
                if (StockCode.Normalize(Path.GetFileNameWithoutExtension(file)) == normalized)
                    return file;
            }
        }
        return null;
    }

    public IReadOnlyList<DailyBar>? ReadBars(string code)
    {
        var path = ResolveKlinePath(code);
        if (path is null)
            return null;
        return KlineCsv.Read(path);
    }

    public IReadOnlyList<SpotQuote> QuotesForScan()
    {
        var universe = ReadUniverse();
        if (universe.Count > 0)
            return universe;

        return ListKlineCodes()
            .Select(code => new SpotQuote { Code = code, Name = code })
            .ToArray();
    }

    private IEnumerable<string> SearchDirectories()
    {
        yield return KlineDirectory;
        if (!string.IsNullOrWhiteSpace(CacheDirectory))
            yield return CacheDirectory;
    }
}

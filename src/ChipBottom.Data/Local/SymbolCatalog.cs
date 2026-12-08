using ChipBottom.ChipCore.Market;
using ChipBottom.Data.Csv;

namespace ChipBottom.Data.Local;

/// <summary>
/// Builds the search index from the active data directory, the built-in samples,
/// kline filenames, and any names previously cached from the board list.
/// </summary>
public static class SymbolCatalog
{
    public const string CacheFileName = "symbols.csv";

    public static IReadOnlyList<SymbolRecord> Load(string? dataDirectory, string? sampleDirectory, string? cacheDirectory)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        void Fill(string code, string? name)
        {
            code = StockCode.Normalize(code);
            if (!IsCode(code))
                return;
            name = (name ?? "").Trim();
            if (!names.TryGetValue(code, out var existing) || (!IsUseful(existing, code) && IsUseful(name, code)))
                names[code] = name;
        }

        void Force(string code, string? name)
        {
            code = StockCode.Normalize(code);
            if (!IsCode(code))
                return;
            name = (name ?? "").Trim();
            if (IsUseful(name, code) || !names.ContainsKey(code))
                names[code] = IsUseful(name, code) ? name : names.GetValueOrDefault(code, "");
        }

        ReadUniverse(sampleDirectory, Fill);
        ReadSymbols(cacheDirectory, Fill);
        ReadKlineCodes(sampleDirectory, Fill);
        ReadKlineCodes(cacheDirectory, Fill);
        ReadKlineCodes(dataDirectory, Fill);
        ReadUniverse(dataDirectory, Force);

        return names
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => SymbolRecord.Create(pair.Key, pair.Value))
            .ToArray();
    }

    public static void MergeIntoCache(string cacheDirectory, IEnumerable<SpotQuote> quotes)
    {
        Directory.CreateDirectory(cacheDirectory);
        var path = Path.Combine(cacheDirectory, CacheFileName);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(path))
        {
            foreach (var quote in UniverseCsv.Read(path))
                names[quote.Code] = quote.Name;
        }

        foreach (var quote in quotes)
        {
            var code = StockCode.Normalize(quote.Code);
            if (!IsCode(code) || !IsUseful(quote.Name, code))
                continue;
            names[code] = quote.Name.Trim();
        }

        var temporary = path + ".tmp";
        CsvTable.Write(
            temporary,
            ["代码", "名称"],
            names.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => (IReadOnlyList<string>)[pair.Key, pair.Value]));
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Keep listed A-shares, including Beijing, and drop names that look delisted.</summary>
    public static IReadOnlyList<SpotQuote> TradableAshare(IEnumerable<SpotQuote> quotes)
    {
        var kept = new List<SpotQuote>();
        foreach (var quote in quotes)
        {
            var code = StockCode.Normalize(quote.Code);
            var name = (quote.Name ?? "").Trim();
            if (!IsCode(code) || !IsListedAshare(code) || !IsUseful(name, code))
                continue;
            if (name.Contains('退', StringComparison.Ordinal))
                continue;
            kept.Add(quote with { Code = code, Name = name });
        }

        return kept;
    }

    public static bool IsListedAshare(string code) =>
        StockCode.IsScreenBoard(code)
        || code.StartsWith("92", StringComparison.Ordinal)
        || code.StartsWith('4')
        || code.StartsWith('8');

    private static void ReadUniverse(string? directory, Action<string, string?> put)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return;
        var path = Path.Combine(directory, "universe.csv");
        if (!File.Exists(path))
            return;
        try
        {
            foreach (var quote in UniverseCsv.Read(path))
                put(quote.Code, quote.Name);
        }
        catch
        {
            // A broken universe file should not disable search for the samples.
        }
    }

    private static void ReadSymbols(string? cacheDirectory, Action<string, string?> put)
    {
        if (string.IsNullOrWhiteSpace(cacheDirectory))
            return;
        var path = Path.Combine(cacheDirectory, CacheFileName);
        if (!File.Exists(path))
            return;
        try
        {
            foreach (var quote in UniverseCsv.Read(path))
                put(quote.Code, quote.Name);
        }
        catch
        {
            // Ignore a half-written cache.
        }
    }

    private static void ReadKlineCodes(string? directory, Action<string, string?> put)
    {
        var klineDir = string.IsNullOrWhiteSpace(directory) ? "" : Path.Combine(directory, "klines");
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(klineDir))
        {
            if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory) && directory.EndsWith("klines", StringComparison.Ordinal))
                klineDir = directory;
            else
                return;
        }

        if (!Directory.Exists(klineDir))
            return;

        foreach (var file in Directory.EnumerateFiles(klineDir, "*.csv"))
            put(Path.GetFileNameWithoutExtension(file), "");
    }

    private static bool IsCode(string code) => code.Length == 6 && code.All(char.IsDigit);

    private static bool IsUseful(string? name, string code) =>
        !string.IsNullOrWhiteSpace(name) && !name.Trim().Equals(code, StringComparison.Ordinal);
}

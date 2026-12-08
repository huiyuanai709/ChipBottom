namespace ChipBottom.ChipCore.Market;

/// <summary>
/// Matches a typed query against code, Chinese name, full pinyin, and pinyin initials.
/// "xinya" and "xy" both hit 新亚制程.
/// </summary>
public static class SymbolSearch
{
    public static IReadOnlyList<SymbolRecord> Search(IEnumerable<SymbolRecord> symbols, string? query, int limit = 12)
    {
        var raw = (query ?? "").Trim();
        if (raw.Length == 0 || limit <= 0 || symbols is null)
            return [];

        var compact = Compact(raw);
        var ranked = new List<(int Score, SymbolRecord Item)>();
        foreach (var symbol in symbols)
        {
            var score = ScoreOf(symbol, raw, compact);
            if (score > 0)
                ranked.Add((score, symbol));
        }

        return ranked
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Item.ShortName.Length)
            .ThenBy(x => x.Item.Code, StringComparer.Ordinal)
            .Take(limit)
            .Select(x => x.Item)
            .ToArray();
    }

    /// <summary>Turn a search box string into a code: a 6-digit token wins, otherwise the best match.</summary>
    public static string? ResolveCode(string? text, IEnumerable<SymbolRecord> symbols)
    {
        var raw = (text ?? "").Trim();
        if (raw.Length == 0)
            return null;

        var token = raw.Split([' ', '\t', '　'], StringSplitOptions.RemoveEmptyEntries)[0];
        var normalized = StockCode.Normalize(token);
        if (normalized.Length == 6 && normalized.All(char.IsDigit))
            return normalized;

        var hit = Search(symbols, raw, 1);
        if (hit.Count > 0)
            return hit[0].Code;
        return normalized.Length > 0 ? normalized : null;
    }

    private static int ScoreOf(SymbolRecord symbol, string raw, string compact)
    {
        var score = 0;
        var code = symbol.Code;
        var digits = DigitsOnly(compact);

        if (digits.Length == 6 && code.Equals(digits, StringComparison.Ordinal))
            score = Math.Max(score, 1000);
        else if (digits.Length is >= 2 and < 6 && code.StartsWith(digits, StringComparison.Ordinal))
            score = Math.Max(score, 860);
        else if (digits.Length is >= 3 and < 6 && code.Contains(digits, StringComparison.Ordinal))
            score = Math.Max(score, 820);
        else if (compact.Length > 0 && code.Contains(compact, StringComparison.OrdinalIgnoreCase))
            score = Math.Max(score, 780);

        if (symbol.Name.Length > 0)
        {
            if (symbol.Name.Equals(raw, StringComparison.Ordinal))
                score = Math.Max(score, 740);
            else if (symbol.Name.Contains(raw, StringComparison.Ordinal))
                score = Math.Max(score, 680);
        }

        if (symbol.ShortName.Length > 0 && !symbol.ShortName.Equals(symbol.Name, StringComparison.Ordinal))
        {
            if (symbol.ShortName.Equals(raw, StringComparison.Ordinal))
                score = Math.Max(score, 760);
            else if (raw.Length >= 2 && symbol.ShortName.Contains(raw, StringComparison.Ordinal))
                score = Math.Max(score, 700);
        }

        if (compact.Length > 0 && symbol.Pinyin.Length > 0)
        {
            if (symbol.Pinyin.StartsWith(compact, StringComparison.Ordinal))
                score = Math.Max(score, 560);
            else if (compact.Length >= 2 && symbol.Pinyin.Contains(compact, StringComparison.Ordinal))
                score = Math.Max(score, 460);
        }

        if (compact.Length > 0 && symbol.ShortPinyin.Length > 0)
        {
            if (symbol.ShortPinyin.Equals(compact, StringComparison.Ordinal))
                score = Math.Max(score, 640);
            else if (symbol.ShortPinyin.StartsWith(compact, StringComparison.Ordinal))
                score = Math.Max(score, 600);
        }

        if (compact.Length > 0 && symbol.Initials.Length > 0)
        {
            if (symbol.Initials.Equals(compact, StringComparison.Ordinal))
                score = Math.Max(score, 440);
            else if (symbol.Initials.StartsWith(compact, StringComparison.Ordinal))
                score = Math.Max(score, 400);
            else if (compact.Length >= 2 && symbol.Initials.Contains(compact, StringComparison.Ordinal))
                score = Math.Max(score, 320);
        }

        if (compact.Length > 0 && symbol.ShortInitials.Length > 0)
        {
            if (symbol.ShortInitials.Equals(compact, StringComparison.Ordinal))
                score = Math.Max(score, 540);
            else if (symbol.ShortInitials.StartsWith(compact, StringComparison.Ordinal))
                score = Math.Max(score, 420);
        }

        return score;
    }

    private static string Compact(string text)
    {
        var chars = text.Where(c => !char.IsWhiteSpace(c)).ToArray();
        return new string(chars).ToLowerInvariant();
    }

    private static string DigitsOnly(string text)
    {
        var digits = text.Where(char.IsDigit).ToArray();
        return digits.Length == text.Length ? text : "";
    }
}

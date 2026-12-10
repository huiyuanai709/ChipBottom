namespace ChipBottom.ChipCore.Market;

public static class StockCode
{
    // Kept identical to docs/reference/screen_bottom_chips.py, including codes the
    // original author marked as uncertain. Membership is tested after Normalize.
    private static readonly HashSet<string> PcbCodes = new(StringComparer.Ordinal)
    {
        "002463", "002916", "002938", "002384", "600183", "688519", "300476",
        "603920", "002815", "603228", "002915", "000823", "002579", "603328",
        "605196", "301041", "002436", "601138", "002475", "002600", "002241",
        "000725", "00981",
    };

    private static readonly string[] PcbNameKeywords = ["电路", "覆铜", "铜箔", "印制板", "PCB"];

    public static string Normalize(string? code)
    {
        var s = (code ?? "").Trim();
        if (s.Length >= 2)
        {
            var prefix = s[..2];
            if (prefix.Equals("sh", StringComparison.OrdinalIgnoreCase)
                || prefix.Equals("sz", StringComparison.OrdinalIgnoreCase)
                || prefix.Equals("bj", StringComparison.OrdinalIgnoreCase))
            {
                s = s[2..];
            }
        }

        var dot = s.IndexOf('.');
        if (dot > 0)
            s = s[..dot];

        s = s.Trim();
        if (s.Length > 0 && s.All(char.IsDigit))
            s = s.PadLeft(6, '0');
        return s;
    }

    public static bool IsStOrDelisting(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        if (name.Contains('退', StringComparison.Ordinal))
            return true;
        return name.Contains("ST", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Boards kept by the reference screen: 00 / 60 / 30 / 68.</summary>
    public static bool IsStarBoard(string? code)
    {
        var c = Normalize(code);
        return c.StartsWith("688", StringComparison.Ordinal) || c.StartsWith("689", StringComparison.Ordinal);
    }

    public static string BoardLabel(string? code)
    {
        var c = Normalize(code);
        if (c.StartsWith("300", StringComparison.Ordinal) || c.StartsWith("301", StringComparison.Ordinal))
            return "创业板";
        if (IsStarBoard(c))
            return "科创板";
        if (c.StartsWith("60", StringComparison.Ordinal))
            return "沪市主板";
        if (c.StartsWith("00", StringComparison.Ordinal))
            return "深市主板";
        if (c.StartsWith("92", StringComparison.Ordinal) || c.StartsWith('4') || c.StartsWith('8'))
            return "北交所";
        return "其他";
    }

    public static bool IsScreenBoard(string? code)
    {
        var c = Normalize(code);
        return c.StartsWith("00", StringComparison.Ordinal)
            || c.StartsWith("60", StringComparison.Ordinal)
            || c.StartsWith("30", StringComparison.Ordinal)
            || c.StartsWith("68", StringComparison.Ordinal);
    }

    public static double LimitPercent(string? code, string? name)
    {
        // The reference script keys the 5% board off the ST letters only.
        if (!string.IsNullOrEmpty(name) && name.Contains("ST", StringComparison.OrdinalIgnoreCase))
            return 5.0;
        var c = Normalize(code);
        if (c.StartsWith("30", StringComparison.Ordinal) || c.StartsWith("68", StringComparison.Ordinal))
            return 20.0;
        return 10.0;
    }

    public static bool IsPcb(string? code, string? name)
    {
        if (PcbCodes.Contains(Normalize(code)))
            return true;
        if (string.IsNullOrEmpty(name))
            return false;
        foreach (var keyword in PcbNameKeywords)
        {
            if (name.Contains(keyword, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Tencent symbol. 5/6/9 follow the reference script (Shanghai). Beijing
    /// prefixes use bj; the reference script folded those into sz.
    /// </summary>
    public static string ToTencentSymbol(string? code)
    {
        var c = Normalize(code);
        if (c.Length == 0)
            return c;
        // 92 is Beijing, so it has to be classified before the Shanghai "9" rule.
        if (c.StartsWith("92", StringComparison.Ordinal)
            || c.StartsWith("43", StringComparison.Ordinal)
            || c.StartsWith("83", StringComparison.Ordinal)
            || c.StartsWith("87", StringComparison.Ordinal)
            || c.StartsWith('4')
            || c.StartsWith('8'))
        {
            return "bj" + c;
        }
        if (c.StartsWith('5') || c.StartsWith('6') || c.StartsWith('9'))
            return "sh" + c;
        return "sz" + c;
    }
}

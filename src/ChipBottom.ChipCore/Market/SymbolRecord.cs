using TinyPinyin;

namespace ChipBottom.ChipCore.Market;

/// <summary>One searchable security: code, display name, full pinyin, and initials.</summary>
public sealed record SymbolRecord(
    string Code,
    string Name,
    string Pinyin,
    string Initials,
    string ShortName,
    string ShortPinyin,
    string ShortInitials)
{
    public string Display => string.IsNullOrWhiteSpace(Name) ? Code : $"{Code} {Name}";

    public static SymbolRecord Create(string code, string? name)
    {
        var normalized = StockCode.Normalize(code);
        var text = (name ?? "").Trim();
        var shortName = StripGenericSuffix(text);
        return new SymbolRecord(
            normalized,
            text,
            Spell(text),
            InitialsOf(text),
            shortName,
            Spell(shortName),
            InitialsOf(shortName));
    }

    /// <summary>沪电股份 → 沪电, so initials "hd" and pinyin "hudian" match the spoken name.</summary>
    public static string StripGenericSuffix(string name)
    {
        var text = name.Trim();
        string[] suffixes = ["股份有限公司", "有限责任公司", "有限公司", "股份", "集团", "控股"];
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var suffix in suffixes)
            {
                if (text.Length > suffix.Length && text.EndsWith(suffix, StringComparison.Ordinal))
                {
                    text = text[..^suffix.Length];
                    changed = true;
                }
            }
        }
        return text;
    }

    private static string Spell(string text) =>
        PinyinHelper.GetPinyin(text, "").ToLowerInvariant();

    private static string InitialsOf(string text) =>
        PinyinHelper.GetPinyinInitials(text).ToLowerInvariant();
}

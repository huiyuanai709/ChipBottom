using TinyPinyin;

namespace ChipBottom.ChipCore.Market;

/// <summary>One searchable security: code, display name, full pinyin, and initials.</summary>
public sealed record SymbolRecord(string Code, string Name, string Pinyin, string Initials)
{
    public string Display => string.IsNullOrWhiteSpace(Name) ? Code : $"{Code} {Name}";

    public static SymbolRecord Create(string code, string? name)
    {
        var normalized = StockCode.Normalize(code);
        var text = (name ?? "").Trim();
        var pinyin = PinyinHelper.GetPinyin(text, "").ToLowerInvariant();
        var initials = PinyinHelper.GetPinyinInitials(text).ToLowerInvariant();
        return new SymbolRecord(normalized, text, pinyin, initials);
    }
}

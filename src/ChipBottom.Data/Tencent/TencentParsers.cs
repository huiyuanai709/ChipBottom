using System.Globalization;
using System.Text.Json;
using ChipBottom.ChipCore.Market;

namespace ChipBottom.Data.Tencent;

public static class TencentParsers
{
    public static IReadOnlyList<DailyBar> ParseKline(string text)
    {
        using var doc = JsonDocument.Parse(Unwrap(text));
        var root = doc.RootElement;
        EnsureOk(root);
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            throw new QuoteFetchException("日K响应里没有 data。");

        JsonElement series = default;
        bool found = false;
        foreach (var property in data.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object)
                continue;
            if (property.Value.TryGetProperty("qfqday", out _) || property.Value.TryGetProperty("day", out _))
            {
                series = property.Value;
                found = true;
                break;
            }
        }
        if (!found)
            throw new QuoteFetchException("日K响应里没有 qfqday。");

        JsonElement rows;
        if (!series.TryGetProperty("qfqday", out rows) && !series.TryGetProperty("day", out rows))
            throw new QuoteFetchException("日K响应里没有 K 线数组。");
        if (rows.ValueKind != JsonValueKind.Array)
            throw new QuoteFetchException("日K数组格式不对。");

        var bars = new List<DailyBar>();
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 5)
                continue;
            if (!TryDate(ReadString(row[0]), out var date))
                continue;
            var open = ReadNumber(row[1]);
            var close = ReadNumber(row[2]);
            var high = ReadNumber(row[3]);
            var low = ReadNumber(row[4]);
            if (open is null || close is null || high is null || low is null)
                continue;
            double volume = row.GetArrayLength() > 5 ? ReadNumber(row[5]) ?? 0 : 0;
            double turnover = row.GetArrayLength() > 7 ? ReadNumber(row[7]) ?? double.NaN : double.NaN;
            double amount = row.GetArrayLength() > 8 ? ReadNumber(row[8]) ?? 0 : 0;
            bars.Add(new DailyBar(date, open.Value, high.Value, low.Value, close.Value, volume, turnover, amount));
        }

        if (bars.Count == 0)
            throw new QuoteFetchException("日K解析后是空的。");

        return bars
            .GroupBy(b => b.Date)
            .Select(g => g.Last())
            .OrderBy(b => b.Date)
            .ToArray();
    }

    public static (int Total, IReadOnlyList<SpotQuote> Rows) ParseBoard(string text)
    {
        using var doc = JsonDocument.Parse(Unwrap(text));
        var root = doc.RootElement;
        EnsureOk(root);
        if (!root.TryGetProperty("data", out var data))
            throw new QuoteFetchException("榜单响应里没有 data。");

        int total = 0;
        if (data.TryGetProperty("total", out var totalEl))
            total = (int)(ReadNumber(totalEl) ?? 0);

        if (!data.TryGetProperty("rank_list", out var list) || list.ValueKind != JsonValueKind.Array)
            throw new QuoteFetchException("榜单响应里没有 rank_list。");

        var rows = new List<SpotQuote>();
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;
            var code = StockCode.Normalize(ReadString(item, "code"));
            if (code.Length == 0)
                continue;
            rows.Add(new SpotQuote
            {
                Code = code,
                Name = ReadString(item, "name"),
                Last = ReadNumber(item, "zxj"),
                ChangePercent = ReadNumber(item, "zdf"),
                TurnoverPercent = ReadNumber(item, "hsl"),
                VolumeRatio = ReadNumber(item, "lb"),
                CircMarketCapYi = ReadNumber(item, "ltsz"),
                TotalMarketCapYi = ReadNumber(item, "zsz"),
                Change5Percent = ReadNumber(item, "zdf_d5"),
            });
        }
        return (total, rows);
    }

    public static string Unwrap(string text)
    {
        text = text.Trim();
        int brace = text.IndexOf('{');
        int eq = text.IndexOf('=');
        if (eq >= 0 && eq < 80 && (brace < 0 || eq < brace))
            text = text[(eq + 1)..];
        return text.Trim().TrimEnd(';').Trim();
    }

    private static void EnsureOk(JsonElement root)
    {
        if (root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.Number && code.GetDouble() != 0)
        {
            var msg = root.TryGetProperty("msg", out var message) ? message.ToString() : "";
            throw new QuoteFetchException(string.IsNullOrWhiteSpace(msg) ? "行情接口返回了错误码。" : msg);
        }
    }

    private static string ReadString(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? "",
            JsonValueKind.Number => element.GetRawText(),
            _ => "",
        };
    }

    private static string ReadString(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var value))
            return "";
        return ReadString(value);
    }

    private static double? ReadNumber(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                return element.GetDouble();
            case JsonValueKind.String:
                var text = element.GetString();
                if (string.IsNullOrWhiteSpace(text))
                    return null;
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
                return null;
            default:
                return null;
        }
    }

    private static double? ReadNumber(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var value))
            return null;
        return ReadNumber(value);
    }

    private static bool TryDate(string text, out DateOnly date)
    {
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;
        return DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}

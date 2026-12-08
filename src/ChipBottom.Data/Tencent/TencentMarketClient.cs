using System.Text.Json;
using ChipBottom.ChipCore.Market;
using ChipBottom.Data.Local;

namespace ChipBottom.Data.Tencent;

/// <summary>
/// Public Tencent quote endpoints used by the reference screen.
/// Failures throw <see cref="QuoteFetchException"/> and never place an order.
/// </summary>
public sealed class TencentMarketClient : IDisposable
{
    public const string KlineEndpoint = "https://proxy.finance.qq.com/ifzqgtimg/appstock/app/newfqkline/get";
    public const string BoardEndpoint = "https://proxy.finance.qq.com/cgi/cgi-bin/rank/hs/getBoardRankList";

    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _nextUtc = DateTime.MinValue;

    public TencentMarketClient(HttpClient? http = null)
    {
        _ownsHttp = http is null;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
    }

    public int IntervalMilliseconds { get; set; } = 400;

    public async Task<IReadOnlyList<DailyBar>> FetchDailyAsync(string code, int bars = 220, CancellationToken cancellationToken = default)
    {
        var symbol = StockCode.ToTencentSymbol(code);
        if (symbol.Length < 8)
            throw new QuoteFetchException($"无法识别代码 {code}。");

        var url = $"{KlineEndpoint}?_var=kline_dayqfq&param={Uri.EscapeDataString($"{symbol},day,,,{bars},qfq")}&r={Random.Shared.NextDouble().ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        Exception? last = null;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var text = await GetAsync(url, cancellationToken).ConfigureAwait(false);
                return TencentParsers.ParseKline(text);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
                await Task.Delay(TimeSpan.FromMilliseconds(300 * (attempt + 1)), cancellationToken).ConfigureAwait(false);
            }
        }
        throw new QuoteFetchException($"日K获取失败（{symbol}）。", last!);
    }

    public async Task<IReadOnlyList<SpotQuote>> FetchBoardAsync(int pages, int pageSize = 200, CancellationToken cancellationToken = default)
    {
        pages = Math.Clamp(pages, 1, 5);
        pageSize = Math.Clamp(pageSize, 20, 200);
        var all = new List<SpotQuote>();
        for (int page = 0; page < pages; page++)
        {
            var url = $"{BoardEndpoint}?_appver=11.17.0&board_code=aStock&sort_type=price&direct=down&offset={page * pageSize}&count={pageSize}";
            var text = await GetAsync(url, cancellationToken).ConfigureAwait(false);
            var (_, rows) = TencentParsers.ParseBoard(text);
            if (rows.Count == 0)
                break;
            all.AddRange(rows);
        }

        return Dedupe(all);
    }

    /// <summary>
    /// Every name on the Tencent A-share board. Pages of 200, paced by <see cref="IntervalMilliseconds"/>.
    /// Stops at <paramref name="maxPages"/> so a bad total cannot spin forever.
    /// </summary>
    public async Task<IReadOnlyList<SpotQuote>> FetchEntireBoardAsync(int maxPages = 40, CancellationToken cancellationToken = default)
    {
        const int pageSize = 200;
        maxPages = Math.Clamp(maxPages, 1, 40);
        var all = new List<SpotQuote>();
        var total = int.MaxValue;
        for (var page = 0; page < maxPages && all.Count < total; page++)
        {
            var url = $"{BoardEndpoint}?_appver=11.17.0&board_code=aStock&sort_type=price&direct=down&offset={page * pageSize}&count={pageSize}";
            var text = await GetAsync(url, cancellationToken).ConfigureAwait(false);
            var (pageTotal, rows) = TencentParsers.ParseBoard(text);
            if (pageTotal > 0)
                total = pageTotal;
            if (rows.Count == 0)
                break;
            all.AddRange(rows);
            if (rows.Count < pageSize)
                break;
        }

        return Dedupe(all);
    }

    /// <summary>
    /// Full A-share code and name list. Tencent board pages first; East Money only if that list is short.
    /// </summary>
    public async Task<IReadOnlyList<SpotQuote>> FetchNameCatalogAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SpotQuote> tencent = [];
        try
        {
            tencent = SymbolCatalog.TradableAshare(await FetchEntireBoardAsync(40, cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (QuoteFetchException)
        {
            tencent = [];
        }

        if (tencent.Count >= 2000)
            return tencent;

        try
        {
            var east = SymbolCatalog.TradableAshare(await FetchEastMoneyAsync(cancellationToken).ConfigureAwait(false));
            if (east.Count > tencent.Count)
                return east;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (QuoteFetchException)
        {
            // Keep whatever Tencent managed to return.
        }

        if (tencent.Count == 0)
            throw new QuoteFetchException("没有拿到 A 股名单。");
        return tencent;
    }

    private async Task<IReadOnlyList<SpotQuote>> FetchEastMoneyAsync(CancellationToken cancellationToken)
    {
        const string fs = "m:0+t:6,m:0+t:80,m:1+t:2,m:1+t:23,m:0+t:81+s:2048";
        const int pageSize = 100;
        var all = new List<SpotQuote>();
        var total = int.MaxValue;
        for (var page = 1; page <= 80 && all.Count < total; page++)
        {
            var url = "https://push2.eastmoney.com/api/qt/clist/get"
                + $"?pn={page}&pz={pageSize}&po=1&np=1&fltt=2&invt=2&fid=f12"
                + "&fs=" + Uri.EscapeDataString(fs)
                + "&fields=f12,f14";
            var text = await GetAsync(url, cancellationToken).ConfigureAwait(false);
            var (pageTotal, rows) = ParseEastMoney(text);
            if (pageTotal > 0)
                total = pageTotal;
            if (rows.Count == 0)
                break;
            all.AddRange(rows);
            if (rows.Count < pageSize)
                break;
        }

        return all;
    }

    internal static (int Total, IReadOnlyList<SpotQuote> Rows) ParseEastMoney(string text)
    {
        using var doc = JsonDocument.Parse(text);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            throw new QuoteFetchException("东财名单没有 data。");
        var total = data.TryGetProperty("total", out var totalEl) && totalEl.TryGetInt32(out var n) ? n : 0;
        if (!data.TryGetProperty("diff", out var diff))
            return (total, []);

        var rows = new List<SpotQuote>();
        if (diff.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in diff.EnumerateArray())
                AddEastMoneyRow(rows, item);
        }
        else if (diff.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in diff.EnumerateObject())
                AddEastMoneyRow(rows, property.Value);
        }

        return (total, rows);
    }

    private static void AddEastMoneyRow(List<SpotQuote> rows, JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return;
        var code = item.TryGetProperty("f12", out var codeEl) ? codeEl.ToString() : "";
        var name = item.TryGetProperty("f14", out var nameEl) ? nameEl.ToString() : "";
        if (string.IsNullOrWhiteSpace(code))
            return;
        rows.Add(new SpotQuote { Code = code, Name = name });
    }

    private static IReadOnlyList<SpotQuote> Dedupe(List<SpotQuote> all) =>
        all.GroupBy(q => StockCode.Normalize(q.Code), StringComparer.Ordinal)
            .Select(g => g.First())
            .ToArray();

    private async Task<string> GetAsync(string url, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var wait = _nextUtc - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
            _nextUtc = DateTime.UtcNow.AddMilliseconds(Math.Clamp(IntervalMilliseconds, 100, 5000));
            using var response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new QuoteFetchException($"行情接口 HTTP {(int)response.StatusCode}。");
            if (string.IsNullOrWhiteSpace(body))
                throw new QuoteFetchException("行情接口返回空内容。");
            return body;
        }
        catch (QuoteFetchException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new QuoteFetchException("行情接口请求失败。", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        if (_ownsHttp)
            _http.Dispose();
        _gate.Dispose();
    }
}

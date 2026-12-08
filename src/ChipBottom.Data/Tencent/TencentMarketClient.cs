using ChipBottom.ChipCore.Market;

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

        return all
            .GroupBy(q => StockCode.Normalize(q.Code), StringComparer.Ordinal)
            .Select(g => g.First())
            .ToArray();
    }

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

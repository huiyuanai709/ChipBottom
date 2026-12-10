using System.Collections.ObjectModel;
using ChipBottom.App.Services;
using ChipBottom.ChipCore.Market;
using ChipBottom.ChipCore.Screen;
using ChipBottom.Data.Csv;
using ChipBottom.Data.Local;
using ChipBottom.Data.Sqlite;
using ChipBottom.Data.Tencent;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChipBottom.App.ViewModels;

public partial class ScreenerViewModel : ObservableObject
{
    private readonly SettingsViewModel _settings;
    private readonly TencentMarketClient _tencent = new();
    private readonly List<ScreenRowViewModel> _all = [];

    private CancellationTokenSource? _scanCancel;

    public ScreenerViewModel(SettingsViewModel settings)
    {
        _settings = settings;
        LoadLastSnapshot();
    }

    public ObservableCollection<ScreenRowViewModel> Visible { get; } = [];

    public bool SuppressOpen { get; private set; }

    public event Action<ScreenRowViewModel>? OpenRequested;

    [ObservableProperty]
    private ScreenRowViewModel? _selected;

    [ObservableProperty]
    private bool _onlyPassed;

    [ObservableProperty]
    private string _summary = "还没有扫描。";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanLocalCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanNetworkCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanCacheCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanRefreshCommand))]
    private bool _isBusy;

    private bool CanRun() => !IsBusy;

    partial void OnOnlyPassedChanged(bool value) => RebuildVisible();

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ScanCacheAsync() => await ScanStoredAsync(refresh: false);

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ScanRefreshAsync() => await ScanStoredAsync(refresh: true);

    [RelayCommand]
    private void StopScan() => _scanCancel?.Cancel();

    [RelayCommand(CanExecute = nameof(CanRun))]
    public async Task ScanLocalAsync()
    {
        if (!_settings.TryCapture(out var settings, out var error))
        {
            Summary = error;
            return;
        }

        IsBusy = true;
        Summary = "正在按当前规则扫描本地 K 线…";
        try
        {
            var directory = _settings.CurrentDataDirectory();
            var rows = await Task.Run(() => ScanDirectory(directory, null, settings.Rules)).ConfigureAwait(true);
            Replace(rows);
            var pass = rows.Count(r => r.PassTight);
            Summary = $"本地数据 {rows.Count} 只，通过 {pass}，未通过 {rows.Count - pass}。目录：{directory}。名单只供观察和对比。";
        }
        catch (Exception ex)
        {
            Summary = "扫描失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ScanNetworkAsync()
    {
        if (!_settings.TryCapture(out var settings, out var error))
        {
            Summary = error;
            return;
        }

        IsBusy = true;
        Summary = "正在限速拉取腾讯榜单。这不是全市场扫描。";
        try
        {
            _tencent.IntervalMilliseconds = settings.RequestIntervalMs;
            var board = await _tencent.FetchBoardAsync(settings.BoardPages).ConfigureAwait(true);
            var directory = _settings.CurrentDataDirectory();
            var cache = SamplePaths.CacheKlines();
            var store = new LocalMarketStore(directory, cache);
            int fetched = 0;
            int failed = 0;
            foreach (var quote in board)
            {
                if (fetched >= settings.MaxKlineFetch)
                    break;
                if (store.ResolveKlinePath(quote.Code) is not null)
                    continue;
                try
                {
                    var bars = await _tencent.FetchDailyAsync(quote.Code).ConfigureAwait(true);
                    KlineCsv.Write(Path.Combine(cache, StockCode.Normalize(quote.Code) + ".csv"), bars);
                    fetched++;
                }
                catch
                {
                    failed++;
                }
            }

            var rows = await Task.Run(() => ScoreQuotes(board, store, settings.Rules)).ConfigureAwait(true);
            Replace(rows);
            var pass = rows.Count(r => r.PassTight);
            Summary = $"榜单 {board.Count} 只，本次新补 K 线 {fetched} 只，失败 {failed}。表中 {rows.Count} 只有日K，通过 {pass}。要扫全市场，把完整 universe.csv 和 klines/ 放到数据目录后点「扫描本地」。";
        }
        catch (Exception ex)
        {
            Summary = "联网扫描失败，本地样本仍可扫描。原因：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ScanStoredAsync(bool refresh)
    {
        if (!_settings.TryCapture(out var settings, out var error))
        {
            Summary = error;
            return;
        }

        _scanCancel?.Cancel();
        _scanCancel = new CancellationTokenSource();
        var token = _scanCancel.Token;
        IsBusy = true;
        try
        {
            using var db = new MarketDatabase(MarketDatabase.DefaultPath);
            if (refresh)
            {
                Summary = "正在更新行情名单…";
                _tencent.IntervalMilliseconds = Math.Max(300, settings.RequestIntervalMs);
                var catalog = await _tencent.FetchNameCatalogAsync(token).ConfigureAwait(true);
                db.UpsertQuotes(catalog);
            }

            var quotes = db.LoadQuotes().Where(quote => CheapKeep(quote, settings.Rules)).ToList();
            if (quotes.Count == 0)
            {
                Summary = refresh
                    ? "行情名单是空的。"
                    : "缓存里还没有行情。先点「刷新行情并筛选」，或继续用「扫描本地」。";
                return;
            }

            var rows = new List<ScreenEvaluation>();
            int fetched = 0;
            int reused = 0;
            int failed = 0;
            for (var i = 0; i < quotes.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var quote = quotes[i];
                var stored = db.GetBars(quote.Code);
                IReadOnlyList<DailyBar> bars = stored;
                if (refresh)
                {
                    try
                    {
                        var incoming = await _tencent.FetchDailyAsync(quote.Code, BarHistory.FetchLength(stored.Count), token).ConfigureAwait(true);
                        db.UpsertBars(quote.Code, incoming);
                        bars = BarHistory.Merge(stored, incoming);
                        if (stored.Count == 0)
                            fetched++;
                        else
                            reused++;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch
                    {
                        failed++;
                    }
                }

                if (bars.Count > 0)
                    rows.Add(BottomChipScreen.Evaluate(quote, bars, settings.Rules));
                if (i % 20 == 0 || i == quotes.Count - 1)
                    Summary = $"预设筛选 {i + 1}/{quotes.Count}，通过 {rows.Count(row => row.PassTight)}。";
            }

            rows = rows.OrderByDescending(row => row.PassTight).ThenByDescending(row => row.Score).ThenBy(row => row.Code, StringComparer.Ordinal).ToList();
            var pass = rows.Count(row => row.PassTight);
            var summary = $"缓存筛选 {rows.Count} 只，通过 {pass}。新下载 {fetched}，只补最近K线 {reused}，失败 {failed}。库：{MarketDatabase.DefaultPath}";
            db.SaveSnapshot(summary, rows);
            Replace(rows);
            OnlyPassed = true;
            Summary = summary + " 名单只供观察和对比。";
        }
        catch (OperationCanceledException)
        {
            Summary = "筛选已停止。已处理的结果如果写过缓存，下次仍可打开。";
        }
        catch (Exception ex)
        {
            Summary = "筛选失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void LoadLastSnapshot()
    {
        try
        {
            if (!File.Exists(MarketDatabase.DefaultPath))
                return;
            using var db = new MarketDatabase(MarketDatabase.DefaultPath);
            var (summary, rows) = db.LoadLatestSnapshot();
            if (rows.Count == 0)
                return;
            Replace(rows);
            OnlyPassed = true;
            Summary = string.IsNullOrWhiteSpace(summary) ? "已打开上次缓存的筛选结果。" : summary;
        }
        catch
        {
            Summary = "上次筛选结果打不开，可以重新扫描。";
        }
    }

    private static bool CheapKeep(SpotQuote quote, TightRuleOptions rules)
    {
        var code = StockCode.Normalize(quote.Code);
        var name = quote.Name ?? "";
        if (rules.ExcludeSt && StockCode.IsStOrDelisting(name))
            return false;
        if (rules.UseBoard && !StockCode.IsScreenBoard(code))
            return false;
        if (rules.ExcludeStarBoard && StockCode.IsStarBoard(code))
            return false;
        if (rules.UseMcap && quote.CircMarketCapYi is double mcap && (mcap < rules.McapMinYi || mcap > rules.McapMaxYi))
            return false;
        if (rules.UseMcap && quote.CircMarketCapYi is null)
            return false;
        if (quote.Last is double price && double.IsFinite(price))
        {
            if (rules.UseMinPrice && price < rules.MinPrice)
                return false;
            if (rules.UseMaxPrice && price > rules.MaxPrice)
                return false;
        }
        return true;
    }

    public void RequestOpen()
    {
        if (SuppressOpen || Selected is null)
            return;
        OpenRequested?.Invoke(Selected);
    }

    private static List<ScreenEvaluation> ScanDirectory(string directory, string? cache, TightRuleOptions rules)
    {
        var store = new LocalMarketStore(directory, cache);
        return ScoreQuotes(store.QuotesForScan(), store, rules);
    }

    private static List<ScreenEvaluation> ScoreQuotes(IReadOnlyList<SpotQuote> quotes, LocalMarketStore store, TightRuleOptions rules)
    {
        var rows = new List<ScreenEvaluation>(quotes.Count);
        foreach (var quote in quotes)
        {
            try
            {
                rows.Add(BottomChipScreen.Evaluate(quote, store.ReadBars(quote.Code), rules));
            }
            catch (Exception ex)
            {
                rows.Add(ScreenEvaluation.Unavailable(StockCode.Normalize(quote.Code), quote.Name, ex.Message));
            }
        }

        return rows
            .OrderByDescending(r => r.PassTight)
            .ThenByDescending(r => r.Score)
            .ThenBy(r => r.Code, StringComparer.Ordinal)
            .ToList();
    }

    private void Replace(IReadOnlyList<ScreenEvaluation> rows)
    {
        _all.Clear();
        _all.AddRange(rows.Select(r => new ScreenRowViewModel(r)));
        RebuildVisible();
    }

    private void RebuildVisible()
    {
        SuppressOpen = true;
        try
        {
            Visible.Clear();
            foreach (var row in _all)
            {
                if (!OnlyPassed || row.Passed)
                    Visible.Add(row);
            }
            Selected = null;
        }
        finally
        {
            SuppressOpen = false;
        }
    }
}

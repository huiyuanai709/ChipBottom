using System.Collections.ObjectModel;
using ChipBottom.App.Services;
using ChipBottom.ChipCore.Market;
using ChipBottom.ChipCore.Screen;
using ChipBottom.Data.Csv;
using ChipBottom.Data.Local;
using ChipBottom.Data.Tencent;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChipBottom.App.ViewModels;

public partial class ScreenerViewModel : ObservableObject
{
    private readonly SettingsViewModel _settings;
    private readonly TencentMarketClient _tencent = new();
    private readonly List<ScreenRowViewModel> _all = [];

    public ScreenerViewModel(SettingsViewModel settings) => _settings = settings;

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
    private bool _isBusy;

    private bool CanRun() => !IsBusy;

    partial void OnOnlyPassedChanged(bool value) => RebuildVisible();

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

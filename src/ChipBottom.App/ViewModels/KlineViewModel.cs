using System.Collections.ObjectModel;
using ChipBottom.App.Services;
using ChipBottom.ChipCore.Cyq;
using ChipBottom.ChipCore.Market;
using ChipBottom.ChipCore.Screen;
using ChipBottom.Data.Csv;
using ChipBottom.Data.Local;
using ChipBottom.Data.Tencent;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChipBottom.App.ViewModels;

public partial class KlineViewModel : ObservableObject
{
    private readonly SettingsViewModel _settings;
    private readonly TencentMarketClient _tencent = new();
    private readonly List<SymbolRecord> _index = [];
    private string _indexKey = "";
    private bool _suppressSearch;

    public KlineViewModel(SettingsViewModel settings) => _settings = settings;

    public IReadOnlyList<DailyBar> Bars { get; private set; } = [];

    public ObservableCollection<SymbolRecord> Suggestions { get; } = [];

    [ObservableProperty]
    private string _searchText = "002388 新亚制程";

    [ObservableProperty]
    private SymbolRecord? _highlighted;

    [ObservableProperty]
    private bool _suggestionsOpen;

    [ObservableProperty]
    private string _code = "002388";

    [ObservableProperty]
    private string _stockName = "";

    [ObservableProperty]
    private string _status = "正在打开内置样本 002388。";

    [ObservableProperty]
    private string _source = "";

    [ObservableProperty]
    private bool _showPeakBand = true;

    [ObservableProperty]
    private int _plotVersion;

    [ObservableProperty]
    private CyqSnapshot? _cyq;

    [ObservableProperty]
    private string _ohlcText = "把鼠标移到 K 线上查看开高低收。";

    [ObservableProperty]
    private string _windowText = "—";

    [ObservableProperty]
    private string _peakText = "—";

    [ObservableProperty]
    private string _peakBandText = "—";

    [ObservableProperty]
    private string _vsPeakText = "—";

    [ObservableProperty]
    private string _peakPosText = "—";

    [ObservableProperty]
    private string _lowMassText = "—";

    [ObservableProperty]
    private string _highMassText = "—";

    [ObservableProperty]
    private string _overheadText = "—";

    [ObservableProperty]
    private string _concText = "—";

    [ObservableProperty]
    private string _costText = "—";

    [ObservableProperty]
    private string _pathText = "—";

    [ObservableProperty]
    private string _bandText = "—";

    [ObservableProperty]
    private string _passText = "—";

    [ObservableProperty]
    private string _annotationText = "—";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadLocalCommand))]
    [NotifyCanExecuteChangedFor(nameof(FetchCommand))]
    private bool _isBusy;

    private bool CanRun() => !IsBusy;

    public Task ShowAsync(string code, string? name = null)
    {
        code = StockCode.Normalize(code);
        _suppressSearch = true;
        Code = code;
        if (!string.IsNullOrWhiteSpace(name))
            StockName = name;
        SearchText = string.IsNullOrWhiteSpace(StockName) ? code : $"{code} {StockName}";
        Suggestions.Clear();
        Highlighted = null;
        SuggestionsOpen = false;
        _suppressSearch = false;
        return LoadLocalAsync();
    }

    public void Choose(SymbolRecord symbol)
    {
        _suppressSearch = true;
        Code = symbol.Code;
        StockName = symbol.Name;
        SearchText = symbol.Display;
        Suggestions.Clear();
        Highlighted = null;
        SuggestionsOpen = false;
        _suppressSearch = false;
        _ = LoadLocalAsync();
    }

    public void AcceptSuggestion()
    {
        if (SuggestionsOpen && Highlighted is not null)
        {
            Choose(Highlighted);
            return;
        }

        SuggestionsOpen = false;
        _ = LoadLocalAsync();
    }

    public void MoveSuggestion(int delta)
    {
        if (Suggestions.Count == 0)
            return;
        var index = Highlighted is null ? -1 : Suggestions.IndexOf(Highlighted);
        index = index < 0 ? 0 : Math.Clamp(index + delta, 0, Suggestions.Count - 1);
        Highlighted = Suggestions[index];
        SuggestionsOpen = true;
    }

    public void CloseSuggestions() => SuggestionsOpen = false;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCatalogCommand))]
    private bool _catalogBusy;

    [ObservableProperty]
    private string _catalogStatus = "";

    private int _catalogGate;

    /// <summary>Background full-market name refresh. Failures leave the cached list in place.</summary>
    public void StartBackgroundNameRefresh() => _ = RefreshNamesAsync();

    [RelayCommand(CanExecute = nameof(CanRefreshCatalog))]
    private Task RefreshCatalogAsync() => RefreshNamesAsync();

    private bool CanRefreshCatalog() => !CatalogBusy;

    partial void OnSearchTextChanged(string value)
    {
        if (_suppressSearch)
            return;
        UpdateSuggestions();
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    public async Task LoadLocalAsync()
    {
        var code = ResolveCode();
        if (string.IsNullOrEmpty(code))
        {
            Status = "请输入代码、名称或拼音。";
            return;
        }

        IsBusy = true;
        try
        {
            var directory = _settings.CurrentDataDirectory();
            var store = new LocalMarketStore(directory, SamplePaths.CacheKlines());
            var path = store.ResolveKlinePath(code);
            if (path is null)
            {
                Status = $"在 {directory} 和缓存里都没有 {code} 的日K。可以改数据目录，或点「拉取日K」。";
                return;
            }

            var bars = KlineCsv.Read(path);
            var fromCache = path.StartsWith(SamplePaths.CacheKlines(), StringComparison.Ordinal);
            Publish(code, bars, fromCache ? "缓存中的日K" : "本地 CSV", LookupQuote(store, code));
        }
        catch (Exception ex)
        {
            Status = "读取本地 K 线失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }

        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task FetchAsync()
    {
        var code = ResolveCode();
        if (string.IsNullOrEmpty(code))
        {
            Status = "请输入代码、名称或拼音。";
            return;
        }

        if (!_settings.TryCapture(out var settings, out var error))
        {
            Status = error;
            return;
        }

        IsBusy = true;
        Status = "正在向腾讯拉取前复权日K…";
        try
        {
            _tencent.IntervalMilliseconds = settings.RequestIntervalMs;
            var bars = await _tencent.FetchDailyAsync(code).ConfigureAwait(true);
            var cache = Path.Combine(SamplePaths.CacheKlines(), code + ".csv");
            KlineCsv.Write(cache, bars);
            var store = new LocalMarketStore(_settings.CurrentDataDirectory(), SamplePaths.CacheKlines());
            Publish(code, bars, "腾讯前复权日K（已写入缓存，没有覆盖本地样本）", LookupQuote(store, code));
        }
        catch (Exception ex)
        {
            Status = "日K获取失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void SetHover(int index)
    {
        if (index < 0 || index >= Bars.Count)
            return;
        var bar = Bars[index];
        var turnover = double.IsFinite(bar.TurnoverPercent) ? bar.TurnoverPercent.ToString("0.00") + "%" : "—";
        OhlcText = $"{bar.Date:yyyy-MM-dd}    开 {bar.Open:0.00}    高 {bar.High:0.00}    低 {bar.Low:0.00}    收 {bar.Close:0.00}    换手 {turnover}";
    }

    partial void OnShowPeakBandChanged(bool value) => PlotVersion++;

    private void Publish(string code, IReadOnlyList<DailyBar> bars, string source, SpotQuote quote)
    {
        Code = code;
        Bars = bars;
        if (!string.IsNullOrWhiteSpace(quote.Name))
            StockName = quote.Name;
        else if (string.IsNullOrWhiteSpace(StockName) || StockName == code)
            StockName = code;

        _suppressSearch = true;
        SearchText = string.IsNullOrWhiteSpace(StockName) || StockName == code ? code : $"{code} {StockName}";
        SuggestionsOpen = false;
        _suppressSearch = false;

        Cyq = CyqCalculator.Compute(bars);
        Source = source;
        if (bars.Count > 0)
            SetHover(bars.Count - 1);

        if (!_settings.TryCapture(out var settings, out _))
            settings = new AppSettings();

        var merged = quote with { Code = code, Name = string.IsNullOrWhiteSpace(StockName) ? quote.Name : StockName };
        var eval = BottomChipScreen.Evaluate(merged, bars, settings.Rules);
        FillMetrics(eval, bars.Count);
        Status = Cyq is null
            ? $"{source}：{bars.Count} 根，有效换手数据不够，没有筹码分布。"
            : $"{source}：{bars.Count} 根，最后交易日 {bars[^1].Date:yyyy-MM-dd}。筹码按最近 {Cyq.Bars} 根计算。";
        PlotVersion++;
    }

    private string ResolveCode()
    {
        EnsureIndex();
        var resolved = SymbolSearch.ResolveCode(SearchText, _index);
        if (!string.IsNullOrEmpty(resolved))
        {
            Code = resolved;
            return resolved;
        }

        var fallback = StockCode.Normalize(Code);
        return fallback.Length == 6 ? fallback : "";
    }

    private void EnsureIndex()
    {
        var data = _settings.CurrentDataDirectory();
        var samples = SamplePaths.Find();
        var cache = SamplePaths.CacheRoot();
        var key = data + "|" + samples + "|" + cache;
        if (key == _indexKey)
            return;
        _index.Clear();
        _index.AddRange(SymbolCatalog.Load(data, samples, cache));
        _indexKey = key;
    }

    private void UpdateSuggestions()
    {
        EnsureIndex();
        var hits = SymbolSearch.Search(_index, SearchText, 12);
        Suggestions.Clear();
        foreach (var hit in hits)
            Suggestions.Add(hit);
        Highlighted = Suggestions.FirstOrDefault();
        SuggestionsOpen = Suggestions.Count > 0;
    }

    private async Task RefreshNamesAsync()
    {
        if (Interlocked.CompareExchange(ref _catalogGate, 1, 0) != 0)
        {
            CatalogStatus = "名单正在更新。";
            return;
        }

        CatalogBusy = true;
        try
        {
            CatalogStatus = "正在分页拉取全市场代码和名称…";
            if (!_settings.TryCapture(out var settings, out _))
                settings = new AppSettings();
            _tencent.IntervalMilliseconds = Math.Max(300, settings.RequestIntervalMs);
            var quotes = await _tencent.FetchNameCatalogAsync().ConfigureAwait(true);
            SymbolCatalog.MergeIntoCache(SamplePaths.CacheRoot(), quotes);
            _indexKey = "";
            var reopen = SuggestionsOpen;
            EnsureIndex();
            if (reopen)
                UpdateSuggestions();
            CatalogStatus = $"名单已缓存 {quotes.Count} 只，可离线搜索。当前索引 {_index.Count} 只。";
        }
        catch (Exception ex)
        {
            CatalogStatus = "名单更新失败，仍使用已有缓存。" + ex.Message;
        }
        finally
        {
            CatalogBusy = false;
            Interlocked.Exchange(ref _catalogGate, 0);
        }
    }

    private SpotQuote LookupQuote(LocalMarketStore store, string code)
    {
        var found = store.ReadUniverse().FirstOrDefault(q => q.Code == code);
        return found ?? new SpotQuote { Code = code, Name = StockName };
    }

    private void FillMetrics(ScreenEvaluation eval, int loadedBars)
    {
        var cyq = eval.Cyq;
        if (cyq is null)
        {
            WindowText = loadedBars == 0 ? "没有 K 线" : $"共 {loadedBars} 根，筹码未算出";
            PeakText = PeakBandText = VsPeakText = PeakPosText = "—";
            LowMassText = HighMassText = OverheadText = ConcText = CostText = PathText = "—";
            BandText = eval.Band;
            PassText = eval.FailReasons.Count == 0 ? "—" : string.Join("；", eval.FailReasons);
            AnnotationText = "—";
            return;
        }

        WindowText = $"{cyq.Start:yyyy-MM-dd} 至 {cyq.End:yyyy-MM-dd}，筹码窗口 {cyq.Bars} 根 / 图上 {loadedBars} 根";
        PeakText = cyq.Peak.ToString("0.000");
        PeakBandText = $"{cyq.PeakLow:0.000} – {cyq.PeakHigh:0.000}";
        VsPeakText = cyq.PriceVsPeakPercent.ToString("+0.00;-0.00;0.00") + "%";
        PeakPosText = cyq.PeakPosition.ToString("0.000");
        LowMassText = Pct(cyq.LowMass40);
        HighMassText = Pct(cyq.HighMass40);
        OverheadText = Pct(cyq.Overhead);
        ConcText = $"±5% 锁定 {Pct(cyq.PeakConcentration)}，90% 集中度 {cyq.Conc90:0.000}";
        CostText = $"平均成本 {cyq.AverageCost:0.000}，获利比例 {Pct(cyq.Benefit)}";
        var low60 = double.IsFinite(eval.PriceVsLow60Percent)
            ? $"{eval.PriceVsLow60Percent:+0.0;-0.0;0.0}%（{eval.DaysSinceLow60} 个交易日）"
            : "—";
        PathText = $"距 210 日高点 {cyq.PriceVsHighPercent:+0.0;-0.0;0.0}%，距 60 日低点 {low60}";
        BandText = eval.Band;
        PassText = eval.PassTight ? "符合当前紧规则" : "不符合当前紧规则：" + string.Join("；", eval.FailReasons);
        AnnotationText = eval.Annotations.Count == 0 ? "无额外标注" : string.Join("；", eval.Annotations);
    }

    private static string Pct(double ratio) => double.IsFinite(ratio) ? $"{ratio * 100:0.0}%" : "—";
}

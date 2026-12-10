using System.Collections.ObjectModel;
using System.Globalization;
using ChipBottom.App.Services;
using ChipBottom.ChipCore.Screen;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChipBottom.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    public ObservableCollection<RuleRow> Rules { get; } = [];

    [ObservableProperty]
    private string _dataDirectory = "";

    [ObservableProperty]
    private string _intervalText = "400";

    [ObservableProperty]
    private string _boardPagesText = "1";

    [ObservableProperty]
    private string _maxFetchText = "15";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _resolvedHint = "";

    public static SettingsViewModel Load()
    {
        var vm = new SettingsViewModel();
        vm.Apply(AppSettingsStore.Load());
        return vm;
    }

    public void Apply(AppSettings settings)
    {
        DataDirectory = settings.DataDirectory ?? "";
        IntervalText = settings.RequestIntervalMs.ToString(CultureInfo.InvariantCulture);
        BoardPagesText = settings.BoardPages.ToString(CultureInfo.InvariantCulture);
        MaxFetchText = settings.MaxKlineFetch.ToString(CultureInfo.InvariantCulture);
        FillRules(settings.Rules ?? TightRuleOptions.CreateDefault());
        ResolvedHint = DescribeDirectory();
    }

    partial void OnDataDirectoryChanged(string value) => ResolvedHint = DescribeDirectory();

    public string CurrentDataDirectory()
    {
        if (!string.IsNullOrWhiteSpace(DataDirectory) && Directory.Exists(DataDirectory))
            return DataDirectory;
        return SamplePaths.Find();
    }

    public bool TryCapture(out AppSettings settings, out string error)
    {
        settings = new AppSettings { DataDirectory = DataDirectory.Trim() };
        if (!int.TryParse(IntervalText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var interval))
        {
            error = "请求间隔需要是整数毫秒。";
            return false;
        }
        if (!int.TryParse(BoardPagesText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var pages))
        {
            error = "榜单页数需要是整数。";
            return false;
        }
        if (!int.TryParse(MaxFetchText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var fetch))
        {
            error = "补齐条数需要是整数。";
            return false;
        }

        settings.RequestIntervalMs = Math.Clamp(interval, 100, 5000);
        settings.BoardPages = Math.Clamp(pages, 1, 5);
        settings.MaxKlineFetch = Math.Clamp(fetch, 0, 80);
        if (!TryBuildRules(out var rules, out error))
            return false;
        settings.Rules = rules;
        error = "";
        return true;
    }

    [RelayCommand]
    private void Save()
    {
        if (!TryCapture(out var settings, out var error))
        {
            StatusText = error;
            return;
        }

        AppSettingsStore.Save(settings);
        Apply(settings);
        StatusText = "已保存。筛选和日K会在下一次加载时使用这些设置。";
    }

    [RelayCommand]
    private void ResetRules()
    {
        FillRules(TightRuleOptions.CreateDefault());
        StatusText = "规则已恢复为 2026-12-03 紧规则。需要点保存才会写入磁盘。";
    }

    private void FillRules(TightRuleOptions options)
    {
        Rules.Clear();
        Rules.Add(Flag("st", "排除 ST / 退", "名称里出现 ST 或「退」就不进入名单。", options.ExcludeSt));
        Rules.Add(Flag("board", "仅沪深主板和创业板代码段", "00 / 60 / 30。北交所不进这套紧规则。", options.UseBoard));
        Rules.Add(Flag("star", "排除科创板 688 / 689", "2026-12-10 预设。创业板 300 / 301 保留并标明。", options.ExcludeStarBoard));
        Rules.Add(Pair("mcap", "流通市值（亿）", "闭区间。样本习惯是 25 到 800。", options.UseMcap, options.McapMinYi, options.McapMaxYi, "0.##"));
        Rules.Add(One("minpx", "收盘价不低于（元）", "低价股不进入紧名单。", options.UseMinPrice, options.MinPrice, "0.##"));
        Rules.Add(One("maxpx", "现价不高于（元）", "2026-12-10 预设是 15。", options.UseMaxPrice, options.MaxPrice, "0.##"));
        Rules.Add(One("peakpos", "主峰位置不高于", "0 在 210 日价格区间底部，1 在顶部。", options.UsePeakPos, options.PeakPosMax, "0.00"));
        Rules.Add(One("low", "低位 40% 筹码不低于", "比例，0.70 表示 70%。", options.UseLowMass40, options.LowMass40Min, "0.00"));
        Rules.Add(One("high", "高位 40% 筹码不高于", "高位套牢要薄。", options.UseHighMass40, options.HighMass40Max, "0.00"));
        Rules.Add(One("overhead", "顶部 20% 筹码不高于", "对应规则里的 top20。", options.UseOverhead, options.OverheadMax, "0.00"));
        Rules.Add(One("lock", "主峰 ±5% 锁定不低于", "主峰附近筹码占比。", options.UsePeakConc, options.PeakConcMin, "0.00"));
        Rules.Add(One("c90", "90% 成本集中度不高于", "越小越集中。", options.UseConc90, options.Conc90Max, "0.00"));
        Rules.Add(Pair("pxp", "现价距主峰（%）", "闭区间，默认 -5 到 +22。", options.UsePriceVsPeak, options.PriceVsPeakMin, options.PriceVsPeakMax, "0.##"));
        Rules.Add(One("pxh", "距 210 日高点不高于（%）", "默认 -25，表示至少还低 25%。", options.UsePriceVsHigh, options.PriceVsHighMax, "0.##"));
        Rules.Add(One("range", "60 日振幅不低于", "(最高-最低)/最低。样本若改用最高做分母会不到 60%。", options.UseRange60, options.Range60Min, "0.00"));
        Rules.Add(One("days", "距 60 日低点不超过（交易日）", "反弹要发生在最近十几根 K 线里。", options.UseDaysSinceLow60, options.DaysSinceLow60Max, "0"));
        Rules.Add(One("bounce", "相对 60 日低点涨幅不高于（%）", "已经弹得太高就不再算贴着底部。", options.UseBounce60, options.Bounce60Max, "0.##"));
        Rules.Add(Flag("band", "状态限于启动前或刚启动", "其他状态不进入紧名单。", options.UseLaunchBand));
        Rules.Add(Flag("pre", "只要启动前", "2026-12-10 预设。刚启动不进入这份名单。", options.PrelaunchOnly));
        Rules.Add(One("zt", "近 10 日涨停次数不超过", "另外，连板达到 3 也排除。", options.UseLimitUp, options.LimitUpCountMax, "0"));
        Rules.Add(Flag("peak2", "排除高位第二峰", "第二峰占比 ≥ 0.55 且落在区间上半时排除。", options.UseSecondPeak));
        Rules.Add(Flag("hot", "高换手或量比>10 标成只看缩量", "换手 ≥ 15%，或量比 > 10。不因此剔除。", options.AnnotateHotTurnover));
        Rules.Add(Flag("pcb", "大市值 PCB / 硬件降权", "代码表或名称含电路、覆铜、铜箔、印制板、PCB。市值 ≥ 200 亿降得更多。", options.DowngradeLargeCapPcb));
    }

    private bool TryBuildRules(out TightRuleOptions options, out string error)
    {
        options = TightRuleOptions.CreateDefault();
        foreach (var row in Rules)
        {
            switch (row.Key)
            {
                case "st":
                    options.ExcludeSt = row.Enabled;
                    break;
                case "board":
                    options.UseBoard = row.Enabled;
                    break;
                case "star":
                    options.ExcludeStarBoard = row.Enabled;
                    break;
                case "mcap":
                    options.UseMcap = row.Enabled;
                    if (!TryPair(row, out var min, out var max, out error))
                        return false;
                    options.McapMinYi = min;
                    options.McapMaxYi = max;
                    break;
                case "minpx":
                    options.UseMinPrice = row.Enabled;
                    if (!TryOne(row, out var minPx, out error))
                        return false;
                    options.MinPrice = minPx;
                    break;
                case "maxpx":
                    options.UseMaxPrice = row.Enabled;
                    if (!TryOne(row, out var maxPx, out error))
                        return false;
                    options.MaxPrice = maxPx;
                    break;
                case "peakpos":
                    options.UsePeakPos = row.Enabled;
                    if (!TryOne(row, out var peakPos, out error))
                        return false;
                    options.PeakPosMax = peakPos;
                    break;
                case "low":
                    options.UseLowMass40 = row.Enabled;
                    if (!TryOne(row, out var low, out error))
                        return false;
                    options.LowMass40Min = low;
                    break;
                case "high":
                    options.UseHighMass40 = row.Enabled;
                    if (!TryOne(row, out var high, out error))
                        return false;
                    options.HighMass40Max = high;
                    break;
                case "overhead":
                    options.UseOverhead = row.Enabled;
                    if (!TryOne(row, out var overhead, out error))
                        return false;
                    options.OverheadMax = overhead;
                    break;
                case "lock":
                    options.UsePeakConc = row.Enabled;
                    if (!TryOne(row, out var lockConc, out error))
                        return false;
                    options.PeakConcMin = lockConc;
                    break;
                case "c90":
                    options.UseConc90 = row.Enabled;
                    if (!TryOne(row, out var conc, out error))
                        return false;
                    options.Conc90Max = conc;
                    break;
                case "pxp":
                    options.UsePriceVsPeak = row.Enabled;
                    if (!TryPair(row, out var pxMin, out var pxMax, out error))
                        return false;
                    options.PriceVsPeakMin = pxMin;
                    options.PriceVsPeakMax = pxMax;
                    break;
                case "pxh":
                    options.UsePriceVsHigh = row.Enabled;
                    if (!TryOne(row, out var pxh, out error))
                        return false;
                    options.PriceVsHighMax = pxh;
                    break;
                case "range":
                    options.UseRange60 = row.Enabled;
                    if (!TryOne(row, out var range, out error))
                        return false;
                    options.Range60Min = range;
                    break;
                case "days":
                    options.UseDaysSinceLow60 = row.Enabled;
                    if (!TryInt(row, out var days, out error))
                        return false;
                    options.DaysSinceLow60Max = days;
                    break;
                case "bounce":
                    options.UseBounce60 = row.Enabled;
                    if (!TryOne(row, out var bounce, out error))
                        return false;
                    options.Bounce60Max = bounce;
                    break;
                case "band":
                    options.UseLaunchBand = row.Enabled;
                    break;
                case "pre":
                    options.PrelaunchOnly = row.Enabled;
                    break;
                case "zt":
                    options.UseLimitUp = row.Enabled;
                    if (!TryInt(row, out var zt, out error))
                        return false;
                    options.LimitUpCountMax = zt;
                    break;
                case "peak2":
                    options.UseSecondPeak = row.Enabled;
                    break;
                case "hot":
                    options.AnnotateHotTurnover = row.Enabled;
                    break;
                case "pcb":
                    options.DowngradeLargeCapPcb = row.Enabled;
                    break;
            }
        }

        error = "";
        return true;
    }

    private static RuleRow Flag(string key, string title, string hint, bool enabled) => new()
    {
        Key = key,
        Title = title,
        Hint = hint,
        Enabled = enabled,
    };

    private static RuleRow One(string key, string title, string hint, bool enabled, double value, string format) => new()
    {
        Key = key,
        Title = title,
        Hint = hint,
        Enabled = enabled,
        HasPrimary = true,
        PrimaryText = value.ToString(format, CultureInfo.InvariantCulture),
    };

    private static RuleRow Pair(string key, string title, string hint, bool enabled, double left, double right, string format) => new()
    {
        Key = key,
        Title = title,
        Hint = hint,
        Enabled = enabled,
        HasPrimary = true,
        HasSecondary = true,
        PrimaryText = left.ToString(format, CultureInfo.InvariantCulture),
        SecondaryText = right.ToString(format, CultureInfo.InvariantCulture),
    };

    private static bool TryOne(RuleRow row, out double value, out string error)
    {
        if (TryNum(row.PrimaryText, out value))
        {
            error = "";
            return true;
        }
        error = $"「{row.Title}」不是有效数字。";
        return false;
    }

    private static bool TryInt(RuleRow row, out int value, out string error)
    {
        if (int.TryParse(row.PrimaryText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
            || int.TryParse(row.PrimaryText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out value))
        {
            error = "";
            return true;
        }
        error = $"「{row.Title}」不是有效整数。";
        return false;
    }

    private static bool TryPair(RuleRow row, out double left, out double right, out string error)
    {
        left = 0;
        right = 0;
        if (!TryNum(row.PrimaryText, out left) || !TryNum(row.SecondaryText, out right))
        {
            error = $"「{row.Title}」需要两个数字。";
            return false;
        }
        if (left > right)
        {
            error = $"「{row.Title}」的下限不能大于上限。";
            return false;
        }
        error = "";
        return true;
    }

    private static bool TryNum(string text, out double value) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        || double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out value);

    private string DescribeDirectory()
    {
        if (!string.IsNullOrWhiteSpace(DataDirectory) && Directory.Exists(DataDirectory))
            return "扫描会读取该目录的 universe.csv 和 klines/。";
        return "目录为空或不存在时使用内置样本：" + SamplePaths.Find();
    }
}

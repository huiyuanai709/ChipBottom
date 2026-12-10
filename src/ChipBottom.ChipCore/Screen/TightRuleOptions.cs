namespace ChipBottom.ChipCore.Screen;

/// <summary>
/// Tight bottom-peak gates from docs/reference/rules_bottom_chip.json.
/// Each gate can be turned off. Defaults are the published tight set.
/// </summary>
public sealed class TightRuleOptions
{
    public bool UseMcap { get; set; } = true;
    public double McapMinYi { get; set; } = 25;
    public double McapMaxYi { get; set; } = 800;

    public bool ExcludeSt { get; set; } = true;
    public bool UseBoard { get; set; } = true;

    /// <summary>2026-12-10 preset drops STAR Market 688/689. ChiNext 300/301 stays.</summary>
    public bool ExcludeStarBoard { get; set; } = true;

    /// <summary>Preset keeps 启动前 and drops 刚启动.</summary>
    public bool PrelaunchOnly { get; set; } = true;

    public bool UseMaxPrice { get; set; } = true;
    public double MaxPrice { get; set; } = 15;

    public bool UsePeakPos { get; set; } = true;
    public double PeakPosMax { get; set; } = 0.35;

    public bool UseLowMass40 { get; set; } = true;
    public double LowMass40Min { get; set; } = 0.70;

    public bool UseHighMass40 { get; set; } = true;
    public double HighMass40Max { get; set; } = 0.08;

    public bool UseOverhead { get; set; } = true;
    public double OverheadMax { get; set; } = 0.03;

    public bool UsePeakConc { get; set; } = true;
    public double PeakConcMin { get; set; } = 0.25;

    public bool UseConc90 { get; set; } = true;
    public double Conc90Max { get; set; } = 0.25;

    public bool UsePriceVsPeak { get; set; } = true;
    public double PriceVsPeakMin { get; set; } = -5;
    public double PriceVsPeakMax { get; set; } = 22;

    public bool UsePriceVsHigh { get; set; } = true;
    public double PriceVsHighMax { get; set; } = -25;

    /// <summary>(60-day high − 60-day low) / 60-day low. See the README for why the low is the denominator.</summary>
    public bool UseRange60 { get; set; } = true;
    public double Range60Min { get; set; } = 0.60;

    public bool UseDaysSinceLow60 { get; set; } = true;
    public int DaysSinceLow60Max { get; set; } = 12;

    public bool UseBounce60 { get; set; } = true;
    public double Bounce60Max { get; set; } = 42;

    public bool UseLaunchBand { get; set; } = true;

    public bool UseLimitUp { get; set; } = true;
    public int LimitUpCountMax { get; set; } = 2;

    public bool UseSecondPeak { get; set; } = true;
    public bool UseMinPrice { get; set; } = true;
    public double MinPrice { get; set; } = 2.0;

    public bool AnnotateHotTurnover { get; set; } = true;
    public bool DowngradeLargeCapPcb { get; set; } = true;

    public static TightRuleOptions CreateDefault() => new();

    public TightRuleOptions Clone() => new()
    {
        UseMcap = UseMcap,
        McapMinYi = McapMinYi,
        McapMaxYi = McapMaxYi,
        ExcludeSt = ExcludeSt,
        UseBoard = UseBoard,
        ExcludeStarBoard = ExcludeStarBoard,
        PrelaunchOnly = PrelaunchOnly,
        UseMaxPrice = UseMaxPrice,
        MaxPrice = MaxPrice,
        UsePeakPos = UsePeakPos,
        PeakPosMax = PeakPosMax,
        UseLowMass40 = UseLowMass40,
        LowMass40Min = LowMass40Min,
        UseHighMass40 = UseHighMass40,
        HighMass40Max = HighMass40Max,
        UseOverhead = UseOverhead,
        OverheadMax = OverheadMax,
        UsePeakConc = UsePeakConc,
        PeakConcMin = PeakConcMin,
        UseConc90 = UseConc90,
        Conc90Max = Conc90Max,
        UsePriceVsPeak = UsePriceVsPeak,
        PriceVsPeakMin = PriceVsPeakMin,
        PriceVsPeakMax = PriceVsPeakMax,
        UsePriceVsHigh = UsePriceVsHigh,
        PriceVsHighMax = PriceVsHighMax,
        UseRange60 = UseRange60,
        Range60Min = Range60Min,
        UseDaysSinceLow60 = UseDaysSinceLow60,
        DaysSinceLow60Max = DaysSinceLow60Max,
        UseBounce60 = UseBounce60,
        Bounce60Max = Bounce60Max,
        UseLaunchBand = UseLaunchBand,
        UseLimitUp = UseLimitUp,
        LimitUpCountMax = LimitUpCountMax,
        UseSecondPeak = UseSecondPeak,
        UseMinPrice = UseMinPrice,
        MinPrice = MinPrice,
        AnnotateHotTurnover = AnnotateHotTurnover,
        DowngradeLargeCapPcb = DowngradeLargeCapPcb,
    };
}

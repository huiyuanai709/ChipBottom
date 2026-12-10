using ChipBottom.ChipCore.Cyq;

namespace ChipBottom.ChipCore.Screen;

public sealed class ScreenEvaluation
{
    public required string Code { get; init; }
    public string Name { get; init; } = "";
    public string Board { get; init; } = "";
    public bool HasChip { get; init; }
    public double Close { get; init; }
    public double? StoredPeak { get; init; }
    public double? StoredVsPeak { get; init; }
    public double? StoredPeakPos { get; init; }
    public double? StoredLowMass { get; init; }
    public double? StoredConc90 { get; init; }
    public double? TurnoverPercent { get; init; }
    public double? VolumeRatio { get; init; }
    public double? CircMarketCapYi { get; init; }
    public string Band { get; init; } = "";
    public bool PassTight { get; init; }
    public IReadOnlyList<string> FailReasons { get; init; } = [];
    public double Score { get; init; }
    public IReadOnlyList<string> ScoreNotes { get; init; } = [];
    public IReadOnlyList<string> Annotations { get; init; } = [];
    public bool IsPcb { get; init; }
    public CyqSnapshot? Cyq { get; init; }
    public double Low60 { get; init; }
    public double High60 { get; init; }
    public int DaysSinceLow60 { get; init; }
    public double PriceVsLow60Percent { get; init; }
    public double Range60 { get; init; }
    public int LimitUpCount10 { get; init; }
    public int LimitUpStreak { get; init; }
    public string Error { get; init; } = "";

    public static ScreenEvaluation Unavailable(string code, string name, string error) => new()
    {
        Code = code,
        Name = name,
        HasChip = false,
        Band = "未知",
        PassTight = false,
        FailReasons = [error],
        Error = error,
    };
}

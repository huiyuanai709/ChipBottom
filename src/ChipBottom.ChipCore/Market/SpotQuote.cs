namespace ChipBottom.ChipCore.Market;

/// <summary>Optional quote fields layered on top of K-lines. Missing values stay null.</summary>
public sealed record SpotQuote
{
    public required string Code { get; init; }
    public string Name { get; init; } = "";
    public double? Last { get; init; }
    public double? ChangePercent { get; init; }
    public double? TurnoverPercent { get; init; }
    public double? VolumeRatio { get; init; }
    public double? CircMarketCapYi { get; init; }
    public double? TotalMarketCapYi { get; init; }
    public double? Change5Percent { get; init; }
}

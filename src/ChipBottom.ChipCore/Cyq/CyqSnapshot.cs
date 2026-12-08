namespace ChipBottom.ChipCore.Cyq;

/// <summary>
/// Chip distribution as of the last bar. Field meanings match
/// docs/reference/cyq_core.py (the public keys of cyq_last).
/// </summary>
public sealed class CyqSnapshot
{
    public int Bars { get; init; }
    public DateOnly? Start { get; init; }
    public DateOnly? End { get; init; }
    public double RangeLow { get; init; }
    public double RangeHigh { get; init; }
    public double Peak { get; init; }
    public double PeakLow { get; init; }
    public double PeakHigh { get; init; }
    public double PeakConcentration { get; init; }
    public double PeakConcentration8 { get; init; }
    public double PriceVsPeakPercent { get; init; }
    public double PeakPosition { get; init; }
    public double Overhead { get; init; }
    public double LowMass40 { get; init; }
    public double MidMass { get; init; }
    public double HighMass40 { get; init; }
    public double ThinAbove { get; init; }
    public double Peak2 { get; init; }
    public double Peak2Concentration { get; init; }
    public double Peak2Ratio { get; init; }
    public double Benefit { get; init; }
    public double AverageCost { get; init; }
    public double PriceVsAveragePercent { get; init; }
    public double Conc90 { get; init; }
    public double P90Low { get; init; }
    public double P90High { get; init; }
    public double Conc70 { get; init; }
    public double P70Low { get; init; }
    public double P70High { get; init; }
    public int IndexOfLow { get; init; }
    public int IndexOfHigh { get; init; }
    public int DaysSinceLow { get; init; }
    public int DaysSinceHigh { get; init; }
    public double PriceVsLowPercent { get; init; }
    public double PriceVsHighPercent { get; init; }
    public double Return5 { get; init; }
    public double Return10 { get; init; }
    public double Return20 { get; init; }
    public double AverageTurnover { get; init; }
    public double MidRange { get; init; }
    public double Close { get; init; }
    public double MinPrice { get; init; }
    public double MaxPrice { get; init; }
    public double Accuracy { get; init; }
    public double[] Prices { get; init; } = [];
    public double[] Mass { get; init; } = [];
}

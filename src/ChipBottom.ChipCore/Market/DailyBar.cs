namespace ChipBottom.ChipCore.Market;

/// <summary>One forward-adjusted daily bar. Turnover is a percent, e.g. 25.21 means 25.21%.</summary>
public readonly record struct DailyBar(
    DateOnly Date,
    double Open,
    double High,
    double Low,
    double Close,
    double Volume,
    double TurnoverPercent,
    double Amount);

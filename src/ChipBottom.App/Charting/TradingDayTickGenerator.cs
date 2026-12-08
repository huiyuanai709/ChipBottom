namespace ChipBottom.App.Charting;

/// <summary>Labels sequential candle indexes with the trading day's date.</summary>
public sealed class TradingDayTickGenerator : ScottPlot.ITickGenerator
{
    private readonly DateTime[] _dates;

    public TradingDayTickGenerator(IEnumerable<DateTime> dates) => _dates = dates.ToArray();

    public ScottPlot.Tick[] Ticks { get; private set; } = [];

    public int MaxTickCount { get; set; } = 8;

    public void Regenerate(ScottPlot.CoordinateRange range, ScottPlot.Edge edge, ScottPlot.PixelLength size, ScottPlot.Paint paint, ScottPlot.LabelStyle labelStyle)
    {
        if (_dates.Length == 0)
        {
            Ticks = [];
            return;
        }

        int min = Math.Clamp((int)Math.Floor(range.Min), 0, _dates.Length - 1);
        int max = Math.Clamp((int)Math.Ceiling(range.Max), 0, _dates.Length - 1);
        if (max < min)
        {
            Ticks = [];
            return;
        }

        int span = Math.Max(1, max - min);
        int step = Math.Max(1, (int)Math.Ceiling(span / 6.0));
        var ticks = new List<ScottPlot.Tick>();
        int last = -1;
        for (int i = min; i <= max; i += step)
        {
            ticks.Add(ScottPlot.Tick.Major(i, _dates[i].ToString("yyyy-MM-dd")));
            last = i;
        }

        if (last != max)
            ticks.Add(ScottPlot.Tick.Major(max, _dates[max].ToString("yyyy-MM-dd")));
        Ticks = ticks.ToArray();
    }
}

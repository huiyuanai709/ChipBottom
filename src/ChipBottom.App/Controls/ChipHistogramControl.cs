using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ChipBottom.ChipCore.Cyq;

namespace ChipBottom.App.Controls;

public class ChipHistogramControl : Control
{
    public static readonly StyledProperty<CyqSnapshot?> SnapshotProperty =
        AvaloniaProperty.Register<ChipHistogramControl, CyqSnapshot?>(nameof(Snapshot));

    public CyqSnapshot? Snapshot
    {
        get => GetValue(SnapshotProperty);
        set => SetValue(SnapshotProperty, value);
    }

    static ChipHistogramControl()
    {
        AffectsRender<ChipHistogramControl>(SnapshotProperty);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width < 4 || bounds.Height < 4)
            return;

        context.FillRectangle(new SolidColorBrush(Color.Parse("#FBF7F2")), bounds);
        var snap = Snapshot;
        if (snap is null || snap.Prices.Length == 0 || snap.Mass.Length != snap.Prices.Length)
        {
            DrawText(context, "暂无筹码", 12, 12);
            return;
        }

        const double padLeft = 8;
        const double padRight = 8;
        const double padTop = 22;
        const double padBottom = 8;
        double plotW = Math.Max(1, bounds.Width - padLeft - padRight);
        double plotH = Math.Max(1, bounds.Height - padTop - padBottom);
        double minPrice = snap.Prices[0];
        double maxPrice = snap.Prices[^1];
        if (maxPrice <= minPrice)
            maxPrice = minPrice + 1;
        double maxMass = 0;
        for (int i = 0; i < snap.Mass.Length; i++)
            maxMass = Math.Max(maxMass, snap.Mass[i]);
        if (maxMass <= 0)
            maxMass = 1;

        double Y(double price) => padTop + (maxPrice - price) / (maxPrice - minPrice) * plotH;

        var bandTop = Y(snap.PeakHigh);
        var bandBottom = Y(snap.PeakLow);
        context.FillRectangle(
            new SolidColorBrush(Color.FromArgb(48, 245, 158, 11)),
            new Rect(padLeft, Math.Min(bandTop, bandBottom), plotW, Math.Abs(bandBottom - bandTop)));

        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(padLeft, Y(snap.Prices[0])), true);
            for (int i = 0; i < snap.Prices.Length; i++)
                g.LineTo(new Point(padLeft + snap.Mass[i] / maxMass * plotW, Y(snap.Prices[i])));
            g.LineTo(new Point(padLeft, Y(snap.Prices[^1])));
            g.EndFigure(true);
        }

        context.DrawGeometry(new SolidColorBrush(Color.FromArgb(170, 30, 58, 95)), null, geometry);

        double closeY = Y(snap.Close);
        context.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#9F1239")), 1), new Point(padLeft, closeY), new Point(padLeft + plotW, closeY));
        DrawText(context, "筹码分布", 8, 3);
    }

    private void DrawText(DrawingContext context, string text, double x, double y)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.GetCultureInfo("zh-CN"),
            FlowDirection.LeftToRight,
            new Typeface(Avalonia.Media.FontFamily.Default),
            12,
            new SolidColorBrush(Color.Parse("#57534E")));
        context.DrawText(formatted, new Point(x, y));
    }
}

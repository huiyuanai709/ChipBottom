using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ChipBottom.App.Charting;
using ChipBottom.App.ViewModels;
using ScottPlot;
using ScottPlot.Interactivity.UserActionResponses;

namespace ChipBottom.App.Views;

public partial class KlineView : UserControl
{
    private KlineViewModel? _vm;
    private ScottPlot.Plottables.CandlestickPlot? _candles;
    private int _drawnVersion = -1;

    public KlineView()
    {
        InitializeComponent();
        Chart.UserInputProcessor.DoubleLeftClickBenchmark(false);
        Chart.UserInputProcessor.RemoveAll<SingleClickContextMenu>();
        Chart.PointerMoved += OnChartPointerMoved;
        DataContextChanged += (_, _) => Hook();
    }

    private void Hook()
    {
        if (_vm is not null)
            _vm.PropertyChanged -= OnViewModelChanged;
        _vm = DataContext as KlineViewModel;
        if (_vm is not null)
            _vm.PropertyChanged += OnViewModelChanged;
        Redraw(force: true);
    }

    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(KlineViewModel.PlotVersion) or nameof(KlineViewModel.ShowPeakBand))
            Redraw(force: false);
    }

    private void Redraw(bool force)
    {
        if (_vm is null)
            return;
        if (!force && _drawnVersion == _vm.PlotVersion)
            return;
        _drawnVersion = _vm.PlotVersion;
        _candles = CandleChart.Draw(Chart.Plot, _vm.Bars, _vm.Cyq, _vm.ShowPeakBand);
        Chart.Refresh();
    }

    private void OnChartPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_vm is null || _candles is null || _vm.Bars.Count == 0)
            return;
        try
        {
            var point = e.GetPosition(Chart);
            var coordinate = Chart.Plot.GetCoordinates(new Pixel((float)point.X, (float)point.Y), Chart.Plot.Axes.Bottom, Chart.Plot.Axes.Left);
            var hit = _candles.GetOhlcNearX(coordinate.X);
            if (hit is { } found)
                _vm.SetHover(found.index);
        }
        catch
        {
            // The plot may not have axes yet.
        }
    }

    private void ResetZoom_Click(object? sender, RoutedEventArgs e)
    {
        Chart.Plot.Axes.AutoScale();
        Chart.Refresh();
    }
}

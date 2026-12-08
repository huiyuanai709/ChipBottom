using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ChipBottom.App.Charting;
using ChipBottom.App.ViewModels;
using ChipBottom.ChipCore.Market;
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

    private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_vm is null)
            return;
        if (e.Key == Key.Down)
        {
            _vm.MoveSuggestion(1);
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            _vm.MoveSuggestion(-1);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            _vm.AcceptSuggestion();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _vm.CloseSuggestions();
            e.Handled = true;
        }
    }

    private void SuggestList_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_vm is null)
            return;
        var current = e.Source as Visual;
        while (current is not null && current is not ListBoxItem)
            current = current.GetVisualParent();
        if (current is ListBoxItem { DataContext: SymbolRecord symbol })
            _vm.Choose(symbol);
    }
}

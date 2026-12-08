using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ChipBottom.App.ViewModels;

namespace ChipBottom.App.Views;

public partial class ScreenerView : UserControl
{
    private bool _pointerDown;

    public ScreenerView()
    {
        InitializeComponent();
        // Tunnel, including handled events, so a row click is seen before the grid selects it.
        Grid.AddHandler(
            InputElement.PointerPressedEvent,
            (_, _) => _pointerDown = true,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private void Grid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // Ignore the grid's own initial selection so opening the page does not jump away.
        if (!_pointerDown)
            return;
        _pointerDown = false;
        if (DataContext is ScreenerViewModel vm)
            vm.RequestOpen();
    }
}

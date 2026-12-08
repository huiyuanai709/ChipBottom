using Avalonia.Controls;
using ChipBottom.App.ViewModels;

namespace ChipBottom.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainWindowViewModel();
    }
}

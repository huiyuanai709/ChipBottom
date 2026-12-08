using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ChipBottom.App.ViewModels;

namespace ChipBottom.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private async void Browse_Click(object? sender, RoutedEventArgs e)
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null || DataContext is not SettingsViewModel vm)
            return;
        var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择放有 universe.csv 和 klines 的目录",
            AllowMultiple = false,
        });
        if (folders.Count > 0)
            vm.DataDirectory = folders[0].Path.LocalPath;
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChipBottom.App.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel()
    {
        Settings = SettingsViewModel.Load();
        Kline = new KlineViewModel(Settings);
        Screener = new ScreenerViewModel(Settings);
        Screener.OpenRequested += row =>
        {
            PageIndex = 0;
            _ = Kline.ShowAsync(row.Code, row.Name);
        };
        _ = Kline.ShowAsync("002388", "新亚制程");
        _ = Screener.ScanLocalAsync();
        Kline.StartBackgroundNameRefresh();
    }

    public KlineViewModel Kline { get; }
    public ScreenerViewModel Screener { get; }
    public SettingsViewModel Settings { get; }

    [ObservableProperty]
    private int _pageIndex;

    public object CurrentPage => PageIndex switch
    {
        0 => Kline,
        1 => Screener,
        _ => Settings,
    };

    partial void OnPageIndexChanged(int value) => OnPropertyChanged(nameof(CurrentPage));

    [RelayCommand]
    private void ShowKline() => PageIndex = 0;

    [RelayCommand]
    private void ShowScreener() => PageIndex = 1;

    [RelayCommand]
    private void ShowSettings() => PageIndex = 2;
}

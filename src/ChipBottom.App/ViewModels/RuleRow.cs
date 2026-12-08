using CommunityToolkit.Mvvm.ComponentModel;

namespace ChipBottom.App.ViewModels;

public partial class RuleRow : ObservableObject
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public string Hint { get; init; } = "";
    public bool HasPrimary { get; init; }
    public bool HasSecondary { get; init; }

    [ObservableProperty]
    private bool _enabled = true;

    [ObservableProperty]
    private string _primaryText = "";

    [ObservableProperty]
    private string _secondaryText = "";
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShiftTracker.App.Services;

namespace ShiftTracker.App.Models;

public partial class WidgetPartItem : ObservableObject
{
    public string Key { get; init; } = string.Empty;

    public string Label { get; init; } = string.Empty;

    public string DefaultHex { get; init; } = WidgetThemeService.DefaultBg;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewColor))]
    [NotifyPropertyChangedFor(nameof(PreviewTextColor))]
    private string _hexCode = WidgetThemeService.DefaultBg;

    [ObservableProperty]
    private bool _isSelected;

    public Color PreviewColor => Color.FromArgb(
        WidgetThemeService.TryNormalizeHex(HexCode, out var normalized) ? normalized : DefaultHex);

    public Color PreviewTextColor => Color.FromArgb(
        WidgetThemeService.ComputeContrastingTextHex(
            WidgetThemeService.TryNormalizeHex(HexCode, out var normalized) ? normalized : DefaultHex));

    public IRelayCommand<WidgetPartItem>? SelectCommand { get; set; }
}

public partial class WidgetSwatchItem : ObservableObject
{
    public string Name { get; init; } = string.Empty;

    public string HexCode { get; init; } = WidgetThemeService.DefaultBg;

    public Color PreviewColor => Color.FromArgb(HexCode);

    [ObservableProperty]
    private bool _isSelected;

    public IRelayCommand<WidgetSwatchItem>? SelectCommand { get; set; }
}

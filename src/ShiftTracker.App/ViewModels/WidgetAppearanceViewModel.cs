using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShiftTracker.App.Models;
using ShiftTracker.App.Services;

namespace ShiftTracker.App.ViewModels;

public partial class WidgetAppearanceViewModel : ObservableObject
{
    private readonly WidgetThemeService _widgetThemeService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPartLabel))]
    private WidgetPartItem? _selectedPart;

    [ObservableProperty]
    private string _customHexInput = WidgetThemeService.DefaultBg;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    public ObservableCollection<WidgetPartItem> Parts { get; } = [];

    public ObservableCollection<WidgetSwatchItem> Swatches { get; } = [];

    public string SelectedPartLabel => SelectedPart?.Label ?? string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public Color PreviewBgColor => GetPartColor(WidgetThemeService.KeyBg, WidgetThemeService.DefaultBg);

    public Color PreviewTitleColor => GetPartTextColor(WidgetThemeService.KeyBg, WidgetThemeService.DefaultBg);

    public Color PreviewDayColor => GetPartColor(WidgetThemeService.KeyDay, WidgetThemeService.DefaultDay);

    public Color PreviewDayTextColor => GetPartTextColor(WidgetThemeService.KeyDay, WidgetThemeService.DefaultDay);

    public Color PreviewTimeColor => GetPartColor(WidgetThemeService.KeyTime, WidgetThemeService.DefaultTime);

    public Color PreviewTimeTextColor => GetPartTextColor(WidgetThemeService.KeyTime, WidgetThemeService.DefaultTime);

    public Color PreviewWorkplaceColor => GetPartColor(WidgetThemeService.KeyWorkplace, WidgetThemeService.DefaultWorkplace);

    public Color PreviewWorkplaceTextColor => GetPartTextColor(WidgetThemeService.KeyWorkplace, WidgetThemeService.DefaultWorkplace);

    public Color PreviewRoleColor => GetPartColor(WidgetThemeService.KeyRole, WidgetThemeService.DefaultRole);

    public Color PreviewRoleTextColor => GetPartTextColor(WidgetThemeService.KeyRole, WidgetThemeService.DefaultRole);

    public Color PreviewCoworkerColor => GetPartColor(WidgetThemeService.KeyCoworker, WidgetThemeService.DefaultCoworker);

    public Color PreviewCoworkerTextColor => GetPartTextColor(WidgetThemeService.KeyCoworker, WidgetThemeService.DefaultCoworker);

    public Color PreviewBreakColor => GetPartColor(WidgetThemeService.KeyBreak, WidgetThemeService.DefaultBreak);

    public Color PreviewBreakTextColor => GetPartTextColor(WidgetThemeService.KeyBreak, WidgetThemeService.DefaultBreak);

    public WidgetAppearanceViewModel(WidgetThemeService widgetThemeService)
    {
        _widgetThemeService = widgetThemeService;

        foreach (var (key, label, defaultHex) in WidgetThemeService.PartDefinitions)
        {
            Parts.Add(new WidgetPartItem
            {
                Key = key,
                Label = label,
                DefaultHex = defaultHex,
                HexCode = _widgetThemeService.GetHex(key, defaultHex),
                SelectCommand = SelectPartCommand
            });
        }

        foreach (var (name, hex) in WidgetThemeService.PresetSwatches)
        {
            Swatches.Add(new WidgetSwatchItem
            {
                Name = name,
                HexCode = hex,
                SelectCommand = SelectSwatchCommand
            });
        }

        SelectPart(Parts.FirstOrDefault());
    }

    [RelayCommand]
    private void SelectPart(WidgetPartItem? part)
    {
        if (part is null)
        {
            return;
        }

        SelectedPart = part;
        foreach (var item in Parts)
        {
            item.IsSelected = ReferenceEquals(item, part);
        }

        CustomHexInput = part.HexCode;
        ErrorMessage = string.Empty;
        SyncSelectedSwatch(part.HexCode);
    }

    [RelayCommand]
    private void SelectSwatch(WidgetSwatchItem? swatch)
    {
        if (swatch is null || SelectedPart is null)
        {
            return;
        }

        ApplyHexToSelectedPart(swatch.HexCode);
    }

    [RelayCommand]
    private void ApplyCustomHex()
    {
        if (SelectedPart is null)
        {
            return;
        }

        if (!WidgetThemeService.TryNormalizeHex(CustomHexInput, out var normalized))
        {
            ErrorMessage = "Mã màu Hex không hợp lệ (ví dụ: #FFDDE4 hoặc #800020).";
            return;
        }

        ApplyHexToSelectedPart(normalized);
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        _widgetThemeService.ResetAll();

        foreach (var part in Parts)
        {
            part.HexCode = part.DefaultHex;
        }

        if (SelectedPart is not null)
        {
            CustomHexInput = SelectedPart.HexCode;
            SyncSelectedSwatch(SelectedPart.HexCode);
        }

        ErrorMessage = string.Empty;
        NotifyPreviewChanged();
    }

    [RelayCommand]
    private async Task DoneAsync()
    {
        WidgetThemeService.NotifyWidgetChanged();
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        await Shell.Current.GoToAsync("..");
    }

    private void ApplyHexToSelectedPart(string hex)
    {
        if (SelectedPart is null || !WidgetThemeService.TryNormalizeHex(hex, out var normalized))
        {
            return;
        }

        SelectedPart.HexCode = normalized;
        CustomHexInput = normalized;
        ErrorMessage = string.Empty;
        _widgetThemeService.SetHex(SelectedPart.Key, normalized);
        SyncSelectedSwatch(normalized);
        NotifyPreviewChanged();
    }

    private void SyncSelectedSwatch(string hex)
    {
        foreach (var swatch in Swatches)
        {
            swatch.IsSelected = string.Equals(swatch.HexCode, hex, StringComparison.OrdinalIgnoreCase);
        }
    }

    private Color GetPartColor(string key, string fallback)
    {
        var part = Parts.FirstOrDefault(p => p.Key == key);
        var hex = part?.HexCode ?? _widgetThemeService.GetHex(key, fallback);
        return Color.FromArgb(WidgetThemeService.TryNormalizeHex(hex, out var normalized) ? normalized : fallback);
    }

    private Color GetPartTextColor(string key, string fallback)
    {
        var part = Parts.FirstOrDefault(p => p.Key == key);
        var hex = part?.HexCode ?? _widgetThemeService.GetHex(key, fallback);
        return Color.FromArgb(WidgetThemeService.ComputeContrastingTextHex(hex));
    }

    private void NotifyPreviewChanged()
    {
        OnPropertyChanged(nameof(PreviewBgColor));
        OnPropertyChanged(nameof(PreviewTitleColor));
        OnPropertyChanged(nameof(PreviewDayColor));
        OnPropertyChanged(nameof(PreviewDayTextColor));
        OnPropertyChanged(nameof(PreviewTimeColor));
        OnPropertyChanged(nameof(PreviewTimeTextColor));
        OnPropertyChanged(nameof(PreviewWorkplaceColor));
        OnPropertyChanged(nameof(PreviewWorkplaceTextColor));
        OnPropertyChanged(nameof(PreviewRoleColor));
        OnPropertyChanged(nameof(PreviewRoleTextColor));
        OnPropertyChanged(nameof(PreviewCoworkerColor));
        OnPropertyChanged(nameof(PreviewCoworkerTextColor));
        OnPropertyChanged(nameof(PreviewBreakColor));
        OnPropertyChanged(nameof(PreviewBreakTextColor));
    }
}

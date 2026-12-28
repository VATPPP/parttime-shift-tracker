using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShiftTracker.App.Models;
using ShiftTracker.App.Services;

namespace ShiftTracker.App.ViewModels;

public partial class WorkplaceColorItem : ObservableObject
{
    public string HexCode { get; init; } = "#7C3AED";

    public Color PreviewColor => Color.FromArgb(HexCode);

    [ObservableProperty]
    private bool _isSelected;

    public IRelayCommand<WorkplaceColorItem>? SelectCommand { get; set; }
}

[QueryProperty(nameof(WorkplaceId), "workplaceId")]
public partial class WorkplaceEditorViewModel : ObservableObject
{
    private readonly DatabaseService _databaseService;
    private readonly WorkspaceContextService _workspaceContext;
    private Workplace _editingWorkplace = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle))]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    private int _workplaceId;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _selectedColorHex = Workplace.ColorPalette[0];

    [ObservableProperty]
    private string _defaultHourlyRateText = "22000";

    [ObservableProperty]
    private bool _isOtEnabled = true;

    [ObservableProperty]
    private TimeSpan _otThresholdTime = WorkShift.OtThresholdTime;

    [ObservableProperty]
    private string _otMultiplierText = "2";

    [ObservableProperty]
    private bool _isHolidayEnabled = true;

    [ObservableProperty]
    private string _holidayRegularMultiplierText = "2";

    [ObservableProperty]
    private string _holidayOtMultiplierText = "4";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLateNone))]
    [NotifyPropertyChangedFor(nameof(IsLatePerMinute))]
    [NotifyPropertyChangedFor(nameof(IsLateFixed))]
    [NotifyPropertyChangedFor(nameof(ShowFreeLateThreshold))]
    private LatePenaltyMode _latePenaltyMode = LatePenaltyMode.PerMinute;

    [ObservableProperty]
    private string _freeLateMinutesText = "4";

    [ObservableProperty]
    private string _latePenaltyPerMinuteText = "1000";

    [ObservableProperty]
    private string _fixedLatePenaltyAmountText = "20000";

    [ObservableProperty]
    private TimeSpan _firstPresetStart = WorkShift.FirstPresetStart;

    [ObservableProperty]
    private TimeSpan _firstPresetEnd = WorkShift.FirstPresetEnd;

    [ObservableProperty]
    private TimeSpan _secondPresetStart = WorkShift.SecondPresetStart;

    [ObservableProperty]
    private TimeSpan _secondPresetEnd = WorkShift.SecondPresetEnd;

    [ObservableProperty]
    private bool _canArchive;

    [ObservableProperty]
    private bool _isSaving;

    public ObservableCollection<WorkplaceColorItem> ColorOptions { get; } = [];

    public bool IsEditing => WorkplaceId > 0;

    public string PageTitle => IsEditing ? "Chỉnh sửa nơi làm" : "Thêm nơi làm mới";

    public bool IsLateNone => LatePenaltyMode == LatePenaltyMode.None;

    public bool IsLatePerMinute => LatePenaltyMode == LatePenaltyMode.PerMinute;

    public bool IsLateFixed => LatePenaltyMode == LatePenaltyMode.FixedPerOccurrence;

    public bool ShowFreeLateThreshold => LatePenaltyMode != LatePenaltyMode.None;

    public WorkplaceEditorViewModel(
        DatabaseService databaseService,
        WorkspaceContextService workspaceContext)
    {
        _databaseService = databaseService;
        _workspaceContext = workspaceContext;

        InitColorOptions();
    }

    async partial void OnWorkplaceIdChanged(int value)
    {
        if (value <= 0)
        {
            return;
        }

        await LoadWorkplaceAsync(value);
    }

    private void InitColorOptions()
    {
        ColorOptions.Clear();
        foreach (var hex in Workplace.ColorPalette)
        {
            ColorOptions.Add(new WorkplaceColorItem
            {
                HexCode = hex,
                IsSelected = string.Equals(hex, SelectedColorHex, StringComparison.OrdinalIgnoreCase),
                SelectCommand = SelectColorCommand
            });
        }
    }

    private void UpdateColorSelection(string hex)
    {
        foreach (var item in ColorOptions)
        {
            item.IsSelected = string.Equals(item.HexCode, hex, StringComparison.OrdinalIgnoreCase);
        }
    }

    private async Task LoadWorkplaceAsync(int id)
    {
        var wp = await _databaseService.GetWorkplaceByIdAsync(id);
        if (wp is null)
        {
            return;
        }

        _editingWorkplace = wp;
        Name = wp.Name;
        SelectedColorHex = string.IsNullOrWhiteSpace(wp.ColorHex) ? Workplace.ColorPalette[0] : wp.ColorHex;
        UpdateColorSelection(SelectedColorHex);

        DefaultHourlyRateText = wp.DefaultHourlyRate.ToString("0", CultureInfo.InvariantCulture);
        IsOtEnabled = wp.IsOtEnabled;
        OtThresholdTime = wp.OtThresholdTime;
        OtMultiplierText = wp.OtMultiplier.ToString("0.##", CultureInfo.InvariantCulture);

        IsHolidayEnabled = wp.IsHolidayEnabled;
        HolidayRegularMultiplierText = wp.HolidayRegularMultiplier.ToString("0.##", CultureInfo.InvariantCulture);
        HolidayOtMultiplierText = wp.HolidayOtMultiplier.ToString("0.##", CultureInfo.InvariantCulture);

        LatePenaltyMode = wp.LatePenaltyMode;
        FreeLateMinutesText = wp.FreeLateMinutesThreshold.ToString(CultureInfo.InvariantCulture);
        LatePenaltyPerMinuteText = wp.LatePenaltyPerMinute.ToString("0", CultureInfo.InvariantCulture);
        FixedLatePenaltyAmountText = wp.FixedLatePenaltyAmount.ToString("0", CultureInfo.InvariantCulture);

        FirstPresetStart = wp.FirstPresetStart;
        FirstPresetEnd = wp.FirstPresetEnd;
        SecondPresetStart = wp.SecondPresetStart;
        SecondPresetEnd = wp.SecondPresetEnd;

        var activeList = await _databaseService.GetWorkplacesAsync(includeArchived: false);
        CanArchive = !wp.IsArchived && activeList.Count > 1;
    }

    [RelayCommand]
    private void SelectColor(WorkplaceColorItem? item)
    {
        if (item is null)
        {
            return;
        }

        SelectedColorHex = item.HexCode;
        UpdateColorSelection(item.HexCode);
    }

    [RelayCommand]
    private void SelectLateModeNone() => LatePenaltyMode = LatePenaltyMode.None;

    [RelayCommand]
    private void SelectLateModePerMinute() => LatePenaltyMode = LatePenaltyMode.PerMinute;

    [RelayCommand]
    private void SelectLateModeFixed() => LatePenaltyMode = LatePenaltyMode.FixedPerOccurrence;

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving)
        {
            return;
        }

        var page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
        var trimmedName = Name?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            if (page is not null)
            {
                await page.DisplayAlertAsync("Thiếu thông tin", "Vui lòng nhập tên nơi làm việc.", "Đồng ý");
            }

            return;
        }

        var hourlyRate = ParseNonNegativeDecimal(DefaultHourlyRateText);
        if (hourlyRate <= 0m)
        {
            if (page is not null)
            {
                await page.DisplayAlertAsync("Lương chưa hợp lệ", "Vui lòng nhập mức lương/giờ lớn hơn 0.", "Đồng ý");
            }

            return;
        }

        var otMult = ParsePositiveDecimal(OtMultiplierText, 2m);
        var holidayRegMult = ParsePositiveDecimal(HolidayRegularMultiplierText, 2m);
        var holidayOtMult = ParsePositiveDecimal(HolidayOtMultiplierText, 4m);
        var freeMins = ParseNonNegativeInt(FreeLateMinutesText);
        var perMinPenalty = ParseNonNegativeDecimal(LatePenaltyPerMinuteText);
        var fixedPenalty = ParseNonNegativeDecimal(FixedLatePenaltyAmountText);

        try
        {
            IsSaving = true;

            _editingWorkplace.Id = WorkplaceId;
            _editingWorkplace.Name = trimmedName;
            _editingWorkplace.ColorHex = SelectedColorHex;
            _editingWorkplace.DefaultHourlyRate = hourlyRate;
            _editingWorkplace.IsOtEnabled = IsOtEnabled;
            _editingWorkplace.OtThresholdTime = OtThresholdTime;
            _editingWorkplace.OtMultiplier = otMult;
            _editingWorkplace.IsHolidayEnabled = IsHolidayEnabled;
            _editingWorkplace.HolidayRegularMultiplier = holidayRegMult;
            _editingWorkplace.HolidayOtMultiplier = holidayOtMult;
            _editingWorkplace.LatePenaltyMode = LatePenaltyMode;
            _editingWorkplace.FreeLateMinutesThreshold = freeMins;
            _editingWorkplace.LatePenaltyPerMinute = perMinPenalty;
            _editingWorkplace.FixedLatePenaltyAmount = fixedPenalty;
            _editingWorkplace.FirstPresetStart = FirstPresetStart;
            _editingWorkplace.FirstPresetEnd = FirstPresetEnd;
            _editingWorkplace.SecondPresetStart = SecondPresetStart;
            _editingWorkplace.SecondPresetEnd = SecondPresetEnd;

            await _databaseService.SaveWorkplaceAsync(_editingWorkplace);

            if (_workspaceContext.CurrentWorkplaceId == _editingWorkplace.Id)
            {
                _workspaceContext.SetCurrentWorkplace(_editingWorkplace);
            }

            await Shell.Current.GoToAsync("..");
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task ArchiveAsync()
    {
        if (!IsEditing || IsSaving)
        {
            return;
        }

        var page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
        var activeList = await _databaseService.GetWorkplacesAsync(includeArchived: false);
        if (activeList.Count <= 1)
        {
            if (page is not null)
            {
                await page.DisplayAlertAsync(
                    "Không thể lưu trữ",
                    "Cần giữ lại ít nhất 1 nơi làm việc đang hoạt động.",
                    "Đồng ý");
            }

            return;
        }

        if (page is not null)
        {
            var confirm = await page.DisplayAlertAsync(
                "Lưu trữ nơi làm việc",
                $"Ẩn \"{Name}\" khỏi danh sách chính? Dữ liệu ca làm cũ vẫn được giữ nguyên và bạn có thể khôi phục bất cứ lúc nào.",
                "Lưu trữ",
                "Hủy");
            if (!confirm)
            {
                return;
            }
        }

        try
        {
            IsSaving = true;
            await _databaseService.SetWorkplaceArchivedAsync(WorkplaceId, true);
            await Shell.Current.GoToAsync("..");
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        await Shell.Current.GoToAsync("..");
    }

    private static int ParseNonNegativeInt(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return 0;
        }

        var cleaned = new string(input.Where(char.IsDigit).ToArray());
        return int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
            ? Math.Max(0, result)
            : 0;
    }

    private static decimal ParseNonNegativeDecimal(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return 0m;
        }

        var cleaned = new string(input.Where(char.IsDigit).ToArray());
        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var result)
            ? Math.Max(0m, result)
            : 0m;
    }

    private static decimal ParsePositiveDecimal(string? input, decimal fallback)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return fallback;
        }

        var normalized = input.Trim().Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var result) && result > 0m
            ? result
            : fallback;
    }
}

using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShiftTracker.App.Models;
using ShiftTracker.App.Services;
using ShiftTracker.App.Views;

namespace ShiftTracker.App.ViewModels;

public partial class HomeViewModel : PageChromeViewModelBase
{
    private readonly DatabaseService _databaseService;
    private readonly AnalyticsService _analyticsService;
    private readonly WorkspaceContextService _workspaceContext;
    private readonly UpdateService _updateService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentMonthYearTitle))]
    [NotifyPropertyChangedFor(nameof(CanGoPreviousMonth))]
    [NotifyPropertyChangedFor(nameof(CanGoNextMonth))]
    private int _currentYear = DateTime.Today.Year;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentMonthYearTitle))]
    [NotifyPropertyChangedFor(nameof(CanGoPreviousMonth))]
    [NotifyPropertyChangedFor(nameof(CanGoNextMonth))]
    private int _currentMonth = DateTime.Today.Month;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalNetSalaryFormatted))]
    [NotifyPropertyChangedFor(nameof(TotalWorkDaysText))]
    [NotifyPropertyChangedFor(nameof(TotalShiftCountText))]
    [NotifyPropertyChangedFor(nameof(TotalHoursText))]
    [NotifyPropertyChangedFor(nameof(TotalOtWageFormatted))]
    [NotifyPropertyChangedFor(nameof(TotalPenaltyFormatted))]
    private DashboardSummary _summary = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchivedToggleLabel))]
    private bool _showArchived;

    [ObservableProperty]
    private bool _hasArchivedWorkplaces;

    [ObservableProperty]
    private string _activeWorkplaceCountText = "0 nơi làm";

    public ObservableCollection<WorkplaceOverviewItem> ActiveWorkplaces { get; } = [];

    public ObservableCollection<WorkplaceOverviewItem> ArchivedWorkplaces { get; } = [];

    public bool CanGoPreviousMonth =>
        CurrentYear > MinAllowedYear || (CurrentYear == MinAllowedYear && CurrentMonth > 1);

    public bool CanGoNextMonth =>
        CurrentYear < MaxAllowedYear || (CurrentYear == MaxAllowedYear && CurrentMonth < 12);

    public string CurrentMonthYearTitle =>
        $"Tháng {CurrentMonth:00}/{CurrentYear}";

    public string TotalNetSalaryFormatted =>
        WorkShift.FormatCurrencyK(Summary.TotalNetSalary);

    public string TotalWorkDaysText =>
        $"{Summary.TotalWorkDays} ngày";

    public string TotalShiftCountText =>
        $"{Summary.TotalShiftRecords} ca";

    public string TotalHoursText =>
        $"{Summary.TotalWorkHours:0.#}h";

    public string TotalOtWageFormatted =>
        Summary.TotalOtWage > 0m
            ? $"+{WorkShift.FormatCurrencyK(Summary.TotalOtWage)}"
            : "0k";

    public string TotalPenaltyFormatted =>
        Summary.TotalPenaltyAmount > 0m
            ? $"-{WorkShift.FormatCurrencyK(Summary.TotalPenaltyAmount)}"
            : "0k";

    public string ArchivedToggleLabel =>
        ShowArchived
            ? $"Ẩn nơi làm đã lưu trữ ({ArchivedWorkplaces.Count}) ▴"
            : $"Xem nơi làm đã lưu trữ ({ArchivedWorkplaces.Count}) ▾";

    public string AppVersionDisplay =>
        $"Phiên bản {AppInfo.Current.VersionString}";

    public HomeViewModel(
        DatabaseService databaseService,
        AnalyticsService analyticsService,
        ThemeService themeService,
        WorkspaceContextService workspaceContext,
        UpdateService updateService)
        : base(themeService)
    {
        _databaseService = databaseService;
        _analyticsService = analyticsService;
        _workspaceContext = workspaceContext;
        _updateService = updateService;
    }

    [RelayCommand]
    private async Task LoadHomeDataAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;

            var allWorkplaces = await _databaseService.GetWorkplacesAsync(includeArchived: true);
            var monthShifts = await _databaseService.GetShiftsByMonthAsync(CurrentYear, CurrentMonth, workplaceId: null);

            Summary = _analyticsService.CalculateSummary(monthShifts);

            ActiveWorkplaces.Clear();
            ArchivedWorkplaces.Clear();

            var shiftsByWp = monthShifts
                .GroupBy(s => s.WorkplaceId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var wp in allWorkplaces)
            {
                shiftsByWp.TryGetValue(wp.Id, out var wpShifts);
                wpShifts ??= [];

                var item = new WorkplaceOverviewItem
                {
                    Workplace = wp,
                    WorkDaysCount = wpShifts.Select(s => s.ShiftDate.Date).Distinct().Count(),
                    ShiftCount = wpShifts.Count,
                    TotalHours = wpShifts.Sum(s => s.TotalHours),
                    NetSalary = wpShifts.Sum(s => s.NetShiftSalary),
                    OpenCommand = OpenWorkplaceCommand,
                    EditCommand = EditWorkplaceCommand,
                    RestoreCommand = RestoreWorkplaceCommand
                };

                if (wp.IsArchived)
                {
                    ArchivedWorkplaces.Add(item);
                }
                else
                {
                    ActiveWorkplaces.Add(item);
                }
            }

            ActiveWorkplaceCountText = $"{ActiveWorkplaces.Count} nơi làm";
            HasArchivedWorkplaces = ArchivedWorkplaces.Count > 0;
            if (!HasArchivedWorkplaces)
            {
                ShowArchived = false;
            }

            OnPropertyChanged(nameof(ArchivedToggleLabel));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error in LoadHomeDataAsync: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task PreviousMonthAsync()
    {
        if (!CanGoPreviousMonth)
        {
            return;
        }

        var prev = new DateTime(CurrentYear, CurrentMonth, 1).AddMonths(-1);
        CurrentYear = ClampAllowedYear(prev.Year);
        CurrentMonth = prev.Month;
        await LoadHomeDataAsync();
    }

    [RelayCommand]
    private async Task NextMonthAsync()
    {
        if (!CanGoNextMonth)
        {
            return;
        }

        var next = new DateTime(CurrentYear, CurrentMonth, 1).AddMonths(1);
        CurrentYear = ClampAllowedYear(next.Year);
        CurrentMonth = next.Month;
        await LoadHomeDataAsync();
    }

    [RelayCommand]
    private void OpenQuickJumpPopup()
    {
        OpenQuickJumpForDate(CurrentMonth, CurrentYear);
    }

    [RelayCommand]
    private async Task JumpToTodayAsync()
    {
        CurrentYear = DateTime.Today.Year;
        CurrentMonth = DateTime.Today.Month;
        IsQuickJumpPopupOpen = false;
        await LoadHomeDataAsync();
    }

    [RelayCommand]
    private async Task ConfirmQuickJumpAsync()
    {
        CurrentYear = ClampAllowedYear(PickerYear);
        CurrentMonth = Math.Clamp(PickerMonth, 1, 12);
        IsQuickJumpPopupOpen = false;
        await LoadHomeDataAsync();
    }

    [RelayCommand]
    private async Task OpenWorkplaceAsync(WorkplaceOverviewItem? item)
    {
        if (item is null)
        {
            return;
        }

        _workspaceContext.SetCurrentWorkplace(item.Workplace);
        await Shell.Current.GoToAsync("///MainShiftPage");
    }

    [RelayCommand]
    private async Task AddWorkplaceAsync()
    {
        await Shell.Current.GoToAsync(nameof(WorkplaceEditorPage));
    }

    [RelayCommand]
    private async Task EditWorkplaceAsync(WorkplaceOverviewItem? item)
    {
        if (item is null)
        {
            return;
        }

        await Shell.Current.GoToAsync($"{nameof(WorkplaceEditorPage)}?workplaceId={item.Workplace.Id}");
    }

    [RelayCommand]
    private async Task RestoreWorkplaceAsync(WorkplaceOverviewItem? item)
    {
        if (item is null)
        {
            return;
        }

        await _databaseService.SetWorkplaceArchivedAsync(item.Workplace.Id, false);
        await LoadHomeDataAsync();
    }

    [RelayCommand]
    private void ToggleShowArchived()
    {
        ShowArchived = !ShowArchived;
    }

    [RelayCommand]
    private async Task CheckForUpdateManualAsync()
    {
        await _updateService.CheckAndPromptUpdateAsync(silentIfUpToDate: false);
    }
}

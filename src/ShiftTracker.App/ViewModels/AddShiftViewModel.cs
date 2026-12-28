using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShiftTracker.App.Models;
using ShiftTracker.App.Services;

namespace ShiftTracker.App.ViewModels;

[QueryProperty(nameof(ShiftId), "shiftId")]
[QueryProperty(nameof(InitialDateString), "initialDate")]
public partial class AddShiftViewModel : ObservableObject
{
    private readonly DatabaseService _databaseService;
    private readonly HolidayService _holidayService;
    private readonly WorkspaceContextService _workspaceContext;
    private Workplace? _activeWorkplace;
    private bool _isLoadingExisting;
    private readonly HashSet<string> _selectedCoworkerNames = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    private WorkShift _currentShift = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle))]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    private int _shiftId;

    [ObservableProperty]
    private string? _initialDateString;

    [ObservableProperty]
    private string _activeWorkplaceName = "Nơi làm việc";

    [ObservableProperty]
    private Color _activeWorkplaceColor = Color.FromArgb(Workplace.ColorPalette[0]);

    [ObservableProperty]
    private string _hourlyRateText = WorkShift.DefaultHourlyRate.ToString("0", CultureInfo.InvariantCulture);

    [ObservableProperty]
    private bool _isHolidayEnabled = true;

    [ObservableProperty]
    private string _holidayMultiplierHintText = "Nhân x2 giờ thường và x4 giờ OT sau 22:00";

    [ObservableProperty]
    private string _lateRuleHintText = "≤ 4 phút: miễn phạt • > 4 phút: 1k/phút";

    [ObservableProperty]
    private string _previewOtLabel = "⚡ Lương tăng ca (OT sau 22:00):";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderDateText))]
    private DateTime _shiftDate = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFirstPreset))]
    [NotifyPropertyChangedFor(nameof(IsSecondPreset))]
    private TimeSpan _startTime = WorkShift.FirstPresetStart;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFirstPreset))]
    [NotifyPropertyChangedFor(nameof(IsSecondPreset))]
    private TimeSpan _endTime = WorkShift.FirstPresetEnd;

    [ObservableProperty]
    private TimeSpan _firstPresetStart = WorkShift.FirstPresetStart;

    [ObservableProperty]
    private TimeSpan _firstPresetEnd = WorkShift.FirstPresetEnd;

    [ObservableProperty]
    private TimeSpan _secondPresetStart = WorkShift.SecondPresetStart;

    [ObservableProperty]
    private TimeSpan _secondPresetEnd = WorkShift.SecondPresetEnd;

    [ObservableProperty]
    private bool _isHoliday;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHolidayHint))]
    private string _holidayHintText = string.Empty;

    [ObservableProperty]
    private string _newCoworkerName = string.Empty;

    [ObservableProperty]
    private bool _isManageTagsPopupOpen;

    [ObservableProperty]
    private bool _hasUnpaidBreak;

    [ObservableProperty]
    private string _unpaidBreakHoursText = string.Empty;

    [ObservableProperty]
    private string _unpaidBreakMinutesText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPackingRole))]
    [NotifyPropertyChangedFor(nameof(IsCashierRole))]
    private string _shiftRole = string.Empty;

    [ObservableProperty]
    private bool _hasLate;

    [ObservableProperty]
    private string _lateMinutesText = string.Empty;

    [ObservableProperty]
    private bool _isCoverShift;

    [ObservableProperty]
    private string _shiftNote = string.Empty;

    [ObservableProperty]
    private bool _hasOtherPenalty;

    [ObservableProperty]
    private string _otherPenaltyAmountText = string.Empty;

    [ObservableProperty]
    private string _otherPenaltyNote = string.Empty;

    [ObservableProperty]
    private bool _isSaving;

    public ObservableCollection<ShiftTimeSlot> ExtraTimeSlots { get; } = [];

    public ObservableCollection<CoworkerTagItem> AvailableCoworkerTags { get; } = [];

    public bool HasExtraTimeSlots => ExtraTimeSlots.Count > 0;

    public bool HasAvailableTags => AvailableCoworkerTags.Count > 0;

    public bool HasNoAvailableTags => AvailableCoworkerTags.Count == 0;

    public bool IsEditing => ShiftId > 0;

    public string PageTitle => IsEditing ? "Chỉnh sửa ca làm" : "Thêm ca làm mới";

    public string HeaderDateText =>
        $"{WorkShift.GetVietnameseDayOfWeek(ShiftDate.DayOfWeek)}, {ShiftDate:dd/MM/yyyy}";

    public string FirstPresetLabel =>
        $"{FirstPresetStart:hh\\:mm} - {FirstPresetEnd:hh\\:mm}";

    public string SecondPresetLabel =>
        $"{SecondPresetStart:hh\\:mm} - {SecondPresetEnd:hh\\:mm}";

    public bool IsFirstPreset =>
        ExtraTimeSlots.Count == 0 &&
        StartTime == FirstPresetStart &&
        EndTime == FirstPresetEnd;

    public bool IsSecondPreset =>
        ExtraTimeSlots.Count == 0 &&
        StartTime == SecondPresetStart &&
        EndTime == SecondPresetEnd;

    public bool HasHolidayHint => !string.IsNullOrWhiteSpace(HolidayHintText);

    public bool IsPackingRole =>
        string.Equals(ShiftRole?.Trim(), "Gói đơn", StringComparison.OrdinalIgnoreCase);

    public bool IsCashierRole =>
        string.Equals(ShiftRole?.Trim(), "Thu ngân", StringComparison.OrdinalIgnoreCase);

    public bool PreviewHasBreak => CurrentShift.HasEffectiveUnpaidBreak;

    public string PreviewBreakText =>
        CurrentShift.HasEffectiveUnpaidBreak
            ? $"-{CurrentShift.UnpaidBreakFormatted}"
            : "0p";

    public string PreviewDurationText => CurrentShift.DurationFormatted;

    public string PreviewRegularWageText => WorkShift.FormatCurrencyK(CurrentShift.RegularWage);

    public bool PreviewHasOt => CurrentShift.HasOt;

    public string PreviewOtText =>
        CurrentShift.HasOt
            ? $"+{WorkShift.FormatCurrencyK(CurrentShift.OtWage)} ({(int)Math.Round(CurrentShift.OtMinutes)} phút)"
            : "0k";

    public bool PreviewHasLatePenalty => CurrentShift.LateMinutes > 0;

    public string PreviewLatePenaltyText =>
        CurrentShift.LateMinutes <= 0
            ? "0k"
            : CurrentShift.LatePenaltyMode == LatePenaltyMode.None
                ? $"0k (Trễ {CurrentShift.LateMinutes}p - Không phạt)"
                : CurrentShift.IsLatePenalized
                    ? $"-{WorkShift.FormatCurrencyK(CurrentShift.LatePenaltyAmount)} ({CurrentShift.LateMinutes} phút)"
                    : $"0k (Trễ {CurrentShift.LateMinutes}p - Miễn phạt)";

    public bool PreviewHasOtherPenalty =>
        CurrentShift.HasOtherPenalty && CurrentShift.EffectiveOtherPenaltyAmount > 0m;

    public string PreviewOtherPenaltyText =>
        $"-{WorkShift.FormatCurrencyK(CurrentShift.EffectiveOtherPenaltyAmount)}";

    public string PreviewNetSalaryText => CurrentShift.NetShiftSalaryFormatted;

    public AddShiftViewModel(
        DatabaseService databaseService,
        HolidayService holidayService,
        WorkspaceContextService workspaceContext)
    {
        _databaseService = databaseService;
        _holidayService = holidayService;
        _workspaceContext = workspaceContext;

        if (_workspaceContext.CurrentWorkplace is not null)
        {
            ApplyWorkplaceContext(_workspaceContext.CurrentWorkplace, applyShiftDefaults: true);
        }

        CheckHolidayForDate(ShiftDate, autoToggle: IsHolidayEnabled);
        SyncToCurrentShift();
        _ = InitializeNewShiftAsync();
    }

    private async Task InitializeNewShiftAsync()
    {
        if (IsEditing)
        {
            return;
        }

        var wp = await _workspaceContext.EnsureCurrentWorkplaceAsync(_databaseService);
        if (IsEditing)
        {
            return;
        }

        ApplyWorkplaceContext(wp, applyShiftDefaults: true);
        CheckHolidayForDate(ShiftDate, autoToggle: IsHolidayEnabled);
        SyncToCurrentShift();
        await LoadSavedTagsAsync();
    }

    private void ApplyWorkplaceContext(Workplace wp, bool applyShiftDefaults)
    {
        _activeWorkplace = wp;
        ActiveWorkplaceName = wp.Name;
        ActiveWorkplaceColor = TryParseColor(wp.ColorHex);

        FirstPresetStart = wp.FirstPresetStart;
        FirstPresetEnd = wp.FirstPresetEnd;
        SecondPresetStart = wp.SecondPresetStart;
        SecondPresetEnd = wp.SecondPresetEnd;
        OnPropertyChanged(nameof(FirstPresetLabel));
        OnPropertyChanged(nameof(SecondPresetLabel));
        OnPropertyChanged(nameof(IsFirstPreset));
        OnPropertyChanged(nameof(IsSecondPreset));

        IsHolidayEnabled = wp.IsHolidayEnabled;
        if (!wp.IsHolidayEnabled && applyShiftDefaults)
        {
            IsHoliday = false;
        }

        if (applyShiftDefaults)
        {
            CurrentShift.ApplyWorkplaceDefaults(wp);
            HourlyRateText = CurrentShift.HourlyRate.ToString("0", CultureInfo.InvariantCulture);
            StartTime = wp.FirstPresetStart;
            EndTime = wp.FirstPresetEnd;
        }

        UpdateRuleHintsFromCurrentShift();
    }

    private void UpdateRuleHintsFromCurrentShift()
    {
        var regMult = CurrentShift.HolidayRegularMultiplierValue > 0m
            ? CurrentShift.HolidayRegularMultiplierValue
            : 2m;
        var otMult = CurrentShift.HolidayOtMultiplierValue > 0m
            ? CurrentShift.HolidayOtMultiplierValue
            : 4m;

        HolidayMultiplierHintText = CurrentShift.IsOtEnabled
            ? $"Nhân x{regMult.ToString("0.#", CultureInfo.InvariantCulture)} giờ thường và x{otMult.ToString("0.#", CultureInfo.InvariantCulture)} giờ OT sau {CurrentShift.OtThreshold:hh\\:mm}"
            : $"Nhân x{regMult.ToString("0.#", CultureInfo.InvariantCulture)} giờ làm trong ngày lễ";

        PreviewOtLabel = CurrentShift.IsOtEnabled
            ? $"⚡ Lương tăng ca (OT sau {CurrentShift.OtThreshold:hh\\:mm}):"
            : "⚡ Lương tăng ca (OT):";

        LateRuleHintText = CurrentShift.LatePenaltyMode switch
        {
            LatePenaltyMode.None => "Nơi làm này không phạt đi trễ",
            LatePenaltyMode.FixedPerOccurrence => CurrentShift.FreeLateMinutes > 0
                ? $"≤ {CurrentShift.FreeLateMinutes} phút: miễn phạt • > {CurrentShift.FreeLateMinutes} phút: {WorkShift.FormatCurrencyK(CurrentShift.FixedLatePenalty)}/lần"
                : $"Phạt cố định {WorkShift.FormatCurrencyK(CurrentShift.FixedLatePenalty)} mỗi lần đi trễ",
            _ => CurrentShift.FreeLateMinutes > 0
                ? $"≤ {CurrentShift.FreeLateMinutes} phút: miễn phạt • > {CurrentShift.FreeLateMinutes} phút: {WorkShift.FormatCurrencyK(CurrentShift.LatePenaltyRate)}/phút"
                : $"Phạt {WorkShift.FormatCurrencyK(CurrentShift.LatePenaltyRate)}/phút đi trễ"
        };
    }

    async partial void OnShiftIdChanged(int value)
    {
        if (value <= 0)
        {
            return;
        }

        await LoadExistingShiftAsync(value);
    }

    partial void OnInitialDateStringChanged(string? value)
    {
        if (IsEditing || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (DateTime.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedDate))
        {
            ShiftDate = parsedDate.Date;
        }
    }

    partial void OnShiftDateChanged(DateTime value)
    {
        CheckHolidayForDate(value, autoToggle: !_isLoadingExisting && IsHolidayEnabled);
        SyncToCurrentShift();
    }

    partial void OnHourlyRateTextChanged(string value) => SyncToCurrentShift();

    partial void OnStartTimeChanged(TimeSpan value) => SyncToCurrentShift();

    partial void OnEndTimeChanged(TimeSpan value) => SyncToCurrentShift();

    partial void OnIsHolidayChanged(bool value) => SyncToCurrentShift();

    partial void OnHasUnpaidBreakChanged(bool value)
    {
        if (!value)
        {
            UnpaidBreakHoursText = string.Empty;
            UnpaidBreakMinutesText = string.Empty;
        }

        SyncToCurrentShift();
    }

    partial void OnUnpaidBreakHoursTextChanged(string value) => SyncToCurrentShift();

    partial void OnUnpaidBreakMinutesTextChanged(string value) => SyncToCurrentShift();

    partial void OnShiftRoleChanged(string value) => SyncToCurrentShift();

    [RelayCommand]
    private void ToggleShiftRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return;
        }

        ShiftRole = string.Equals(ShiftRole?.Trim(), role.Trim(), StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : role.Trim();
    }

    partial void OnHasLateChanged(bool value)
    {
        if (!value)
        {
            LateMinutesText = string.Empty;
        }

        SyncToCurrentShift();
    }

    partial void OnLateMinutesTextChanged(string value) => SyncToCurrentShift();

    partial void OnIsCoverShiftChanged(bool value)
    {
        if (!value)
        {
            ShiftNote = string.Empty;
        }

        SyncToCurrentShift();
    }

    partial void OnShiftNoteChanged(string value) => SyncToCurrentShift();

    partial void OnHasOtherPenaltyChanged(bool value)
    {
        if (!value)
        {
            OtherPenaltyAmountText = string.Empty;
            OtherPenaltyNote = string.Empty;
        }

        SyncToCurrentShift();
    }

    partial void OnOtherPenaltyAmountTextChanged(string value) => SyncToCurrentShift();

    partial void OnOtherPenaltyNoteChanged(string value) => SyncToCurrentShift();

    [RelayCommand]
    private void SelectFirstPreset()
    {
        StartTime = FirstPresetStart;
        EndTime = FirstPresetEnd;
        OnPropertyChanged(nameof(IsFirstPreset));
        OnPropertyChanged(nameof(IsSecondPreset));
    }

    [RelayCommand]
    private void SelectSecondPreset()
    {
        StartTime = SecondPresetStart;
        EndTime = SecondPresetEnd;
        OnPropertyChanged(nameof(IsFirstPreset));
        OnPropertyChanged(nameof(IsSecondPreset));
    }

    [RelayCommand]
    private void AddTimeSlot()
    {
        var defaultStart = ExtraTimeSlots.Count == 0
            ? new TimeSpan(17, 0, 0)
            : ExtraTimeSlots[^1].EndTime;
        var defaultEnd = new TimeSpan(22, 0, 0);
        if (defaultEnd <= defaultStart)
        {
            defaultEnd = defaultStart.Add(TimeSpan.FromHours(4));
        }

        var slot = new ShiftTimeSlot(defaultStart, defaultEnd, SyncToCurrentShift)
        {
            SlotIndex = ExtraTimeSlots.Count + 2,
            CanRemove = true,
            RemoveCommand = RemoveTimeSlotCommand
        };

        ExtraTimeSlots.Add(slot);
        ReindexExtraSlots();
        OnPropertyChanged(nameof(HasExtraTimeSlots));
        OnPropertyChanged(nameof(IsFirstPreset));
        OnPropertyChanged(nameof(IsSecondPreset));
        SyncToCurrentShift();
    }

    [RelayCommand]
    private void RemoveTimeSlot(ShiftTimeSlot? slot)
    {
        if (slot is null)
        {
            return;
        }

        ExtraTimeSlots.Remove(slot);
        ReindexExtraSlots();
        OnPropertyChanged(nameof(HasExtraTimeSlots));
        OnPropertyChanged(nameof(IsFirstPreset));
        OnPropertyChanged(nameof(IsSecondPreset));
        SyncToCurrentShift();
    }

    [RelayCommand]
    private void OpenManageTagsPopup()
    {
        NewCoworkerName = string.Empty;
        IsManageTagsPopupOpen = true;
    }

    [RelayCommand]
    private void CloseManageTagsPopup()
    {
        NewCoworkerName = string.Empty;
        IsManageTagsPopupOpen = false;
    }

    [RelayCommand]
    private void ToggleCoworkerTag(CoworkerTagItem? tag)
    {
        if (tag is null)
        {
            return;
        }

        tag.IsSelected = !tag.IsSelected;
        if (tag.IsSelected)
        {
            _selectedCoworkerNames.Add(tag.Name);
        }
        else
        {
            _selectedCoworkerNames.Remove(tag.Name);
        }

        SyncToCurrentShift();
    }

    [RelayCommand]
    private async Task AddCoworkerTagAsync()
    {
        if (string.IsNullOrWhiteSpace(NewCoworkerName))
        {
            return;
        }

        var wpId = _activeWorkplace?.Id ?? _workspaceContext.CurrentWorkplaceId;
        var names = NewCoworkerName
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var rawName in names)
        {
            var trimmed = rawName.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            var savedTag = await _databaseService.AddTagAsync(trimmed, wpId);
            if (savedTag is not null)
            {
                _selectedCoworkerNames.Add(savedTag.Name);
            }
        }

        NewCoworkerName = string.Empty;
        await LoadSavedTagsAsync();
        SyncToCurrentShift();
    }

    [RelayCommand]
    private async Task DeleteCoworkerTagAsync(CoworkerTagItem? tag)
    {
        if (tag is null)
        {
            return;
        }

        if (tag.Id > 0)
        {
            await _databaseService.DeleteTagAsync(tag.Id);
        }

        _selectedCoworkerNames.Remove(tag.Name);
        AvailableCoworkerTags.Remove(tag);
        NotifyTagCollectionState();
        SyncToCurrentShift();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving)
        {
            return;
        }

        SyncToCurrentShift();

        var page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;

        if (CurrentShift.TotalMinutes <= 0)
        {
            if (page is not null)
            {
                await page.DisplayAlertAsync(
                    "Giờ làm chưa hợp lệ",
                    "Vui lòng kiểm tra lại Giờ vào và Giờ ra của ca làm.",
                    "Đồng ý");
            }

            return;
        }

        // Warn if shift overlaps with any existing shift across workplaces
        var candidateSlots = GetAllSlots();
        var overlaps = await _databaseService.FindOverlappingShiftsAsync(
            ShiftDate.Date,
            candidateSlots,
            excludeShiftId: ShiftId);

        if (overlaps.Count > 0 && page is not null)
        {
            var detailLines = overlaps
                .Select(o => $"• {o.WorkplaceName}: {o.OverlapText}")
                .ToList();
            var message =
                $"Ca làm ngày {ShiftDate:dd/MM/yyyy} đang bị trùng khung giờ với:\n" +
                string.Join("\n", detailLines) +
                "\n\nBạn vẫn muốn lưu ca này chứ?";

            var proceed = await page.DisplayAlertAsync(
                "Cảnh báo trùng khung giờ ⚠️",
                message,
                "Vẫn lưu",
                "Kiểm tra lại");

            if (!proceed)
            {
                return;
            }
        }

        try
        {
            IsSaving = true;
            if (CurrentShift.WorkplaceId <= 0)
            {
                var wp = _activeWorkplace ?? await _workspaceContext.EnsureCurrentWorkplaceAsync(_databaseService);
                CurrentShift.WorkplaceId = wp.Id;
            }

            CurrentShift.WorkDate = ShiftDate.Date;
            CurrentShift.ShiftDate = ShiftDate.Date;
            await _databaseService.SaveShiftAsync(CurrentShift);
            await Shell.Current.GoToAsync("..");
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!IsEditing || IsSaving)
        {
            return;
        }

        var page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page is not null)
        {
            var confirmed = await page.DisplayAlertAsync(
                "Xóa ca làm",
                "Bạn có chắc chắn muốn xóa ca làm này không?",
                "Xóa",
                "Hủy");

            if (!confirmed)
            {
                return;
            }
        }

        try
        {
            IsSaving = true;
            await _databaseService.DeleteShiftByIdAsync(ShiftId);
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

    public async Task LoadSavedTagsAsync()
    {
        var wpId = _activeWorkplace?.Id ?? _workspaceContext.CurrentWorkplaceId;
        var dbTags = await _databaseService.GetAllTagsAsync(wpId > 0 ? wpId : null);

        foreach (var selectedName in _selectedCoworkerNames.ToList())
        {
            var existsInDb = dbTags.Any(t => string.Equals(t.Name, selectedName, StringComparison.OrdinalIgnoreCase));
            if (!existsInDb)
            {
                var created = await _databaseService.AddTagAsync(selectedName, wpId);
                if (created is not null)
                {
                    dbTags.Add(created);
                }
            }
        }

        AvailableCoworkerTags.Clear();
        foreach (var tag in dbTags.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            AvailableCoworkerTags.Add(new CoworkerTagItem
            {
                Id = tag.Id,
                Name = tag.Name,
                IsSelected = _selectedCoworkerNames.Contains(tag.Name),
                ToggleCommand = ToggleCoworkerTagCommand,
                DeleteCommand = DeleteCoworkerTagCommand
            });
        }

        NotifyTagCollectionState();
    }

    private void NotifyTagCollectionState()
    {
        OnPropertyChanged(nameof(HasAvailableTags));
        OnPropertyChanged(nameof(HasNoAvailableTags));
    }

    private async Task LoadExistingShiftAsync(int id)
    {
        var existing = await _databaseService.GetShiftByIdAsync(id);
        if (existing is null)
        {
            return;
        }

        var wp = await _databaseService.GetWorkplaceByIdAsync(existing.WorkplaceId)
                 ?? await _workspaceContext.EnsureCurrentWorkplaceAsync(_databaseService);

        try
        {
            _isLoadingExisting = true;
            CurrentShift = existing;
            ApplyWorkplaceContext(wp, applyShiftDefaults: false);
            UpdateRuleHintsFromCurrentShift();

            HourlyRateText = existing.HourlyRate.ToString("0", CultureInfo.InvariantCulture);
            ShiftDate = existing.ShiftDate.Date;

            var parsedSlots = ShiftTimeSlot.ParseSlots(existing.TimeSlotsText, existing.StartTime, existing.EndTime);
            StartTime = parsedSlots[0].Start;
            EndTime = parsedSlots[0].End;

            ExtraTimeSlots.Clear();
            for (var i = 1; i < parsedSlots.Count; i++)
            {
                ExtraTimeSlots.Add(new ShiftTimeSlot(parsedSlots[i].Start, parsedSlots[i].End, SyncToCurrentShift)
                {
                    SlotIndex = i + 1,
                    CanRemove = true,
                    RemoveCommand = RemoveTimeSlotCommand
                });
            }

            _selectedCoworkerNames.Clear();
            foreach (var name in existing.CoworkerList)
            {
                _selectedCoworkerNames.Add(name);
            }

            await LoadSavedTagsAsync();

            IsHoliday = existing.IsHoliday;

            ShiftRole = existing.ShiftRole ?? string.Empty;

            HasUnpaidBreak = existing.HasUnpaidBreak || existing.UnpaidBreakMinutes > 0;
            if (existing.UnpaidBreakMinutes > 0)
            {
                var breakHours = existing.UnpaidBreakMinutes / 60;
                var breakMins = existing.UnpaidBreakMinutes % 60;
                UnpaidBreakHoursText = breakHours > 0
                    ? breakHours.ToString(CultureInfo.InvariantCulture)
                    : string.Empty;
                UnpaidBreakMinutesText = breakMins > 0
                    ? breakMins.ToString(CultureInfo.InvariantCulture)
                    : string.Empty;
            }
            else
            {
                UnpaidBreakHoursText = string.Empty;
                UnpaidBreakMinutesText = string.Empty;
            }

            HasLate = existing.HasLate || existing.LateMinutes > 0;
            LateMinutesText = existing.LateMinutes > 0
                ? existing.LateMinutes.ToString(CultureInfo.InvariantCulture)
                : string.Empty;

            IsCoverShift = existing.IsCoverShift || existing.CoverHours > 0 || !string.IsNullOrWhiteSpace(existing.ShiftNote);
            ShiftNote = existing.ShiftNote;

            HasOtherPenalty = existing.HasOtherPenalty;
            OtherPenaltyAmountText = existing.HasOtherPenalty && existing.OtherPenaltyAmount > 0m
                ? existing.OtherPenaltyAmount.ToString("0", CultureInfo.InvariantCulture)
                : string.Empty;
            OtherPenaltyNote = existing.OtherPenaltyNote;

            CheckHolidayForDate(ShiftDate, autoToggle: false);
            OnPropertyChanged(nameof(HasExtraTimeSlots));
        }
        finally
        {
            _isLoadingExisting = false;
            SyncToCurrentShift();
        }
    }

    private List<(TimeSpan Start, TimeSpan End)> GetAllSlots()
    {
        var allSlots = new List<(TimeSpan Start, TimeSpan End)>
        {
            (StartTime, EndTime)
        };
        foreach (var extra in ExtraTimeSlots)
        {
            allSlots.Add((extra.StartTime, extra.EndTime));
        }

        return allSlots;
    }

    private void ReindexExtraSlots()
    {
        for (var i = 0; i < ExtraTimeSlots.Count; i++)
        {
            ExtraTimeSlots[i].SlotIndex = i + 2;
        }
    }

    private void CheckHolidayForDate(DateTime date, bool autoToggle)
    {
        var holidayName = _holidayService.GetHolidayName(date);
        if (holidayName is not null)
        {
            HolidayHintText = $"🏮 Gợi ý ngày lễ: {holidayName}";
            if (autoToggle)
            {
                IsHoliday = true;
            }
        }
        else
        {
            HolidayHintText = string.Empty;
            if (autoToggle)
            {
                IsHoliday = false;
            }
        }
    }

    private void SyncToCurrentShift()
    {
        if (_isLoadingExisting)
        {
            return;
        }

        CurrentShift.Id = ShiftId;
        if (_activeWorkplace is not null && CurrentShift.WorkplaceId <= 0)
        {
            CurrentShift.WorkplaceId = _activeWorkplace.Id;
        }

        var parsedRate = ParseNonNegativeDecimal(HourlyRateText);
        if (parsedRate > 0m)
        {
            CurrentShift.HourlyRate = parsedRate;
        }

        CurrentShift.WorkDate = ShiftDate.Date;
        CurrentShift.ShiftDate = ShiftDate.Date;
        CurrentShift.StartTime = StartTime;
        CurrentShift.EndTime = EndTime;

        var allSlots = GetAllSlots();
        CurrentShift.TimeSlotsText = ShiftTimeSlot.SerializeSlots(allSlots);
        CurrentShift.ShiftType = CurrentShift.TimeSlotsText;

        var selectedNames = AvailableCoworkerTags
            .Where(t => t.IsSelected)
            .Select(t => t.Name)
            .ToList();
        if (selectedNames.Count == 0 && _selectedCoworkerNames.Count > 0)
        {
            selectedNames = _selectedCoworkerNames.ToList();
        }

        CurrentShift.CoworkersText = string.Join(", ", selectedNames);
        CurrentShift.IsHoliday = IsHoliday;

        CurrentShift.ShiftRole = ShiftRole?.Trim() ?? string.Empty;

        CurrentShift.HasUnpaidBreak = HasUnpaidBreak;
        var breakHours = ParseNonNegativeInt(UnpaidBreakHoursText);
        var breakMinutes = ParseNonNegativeInt(UnpaidBreakMinutesText);
        CurrentShift.UnpaidBreakMinutes = HasUnpaidBreak
            ? Math.Max(0, breakHours * 60 + breakMinutes)
            : 0;

        CurrentShift.HasLate = HasLate;
        CurrentShift.LateMinutes = HasLate
            ? ParseNonNegativeInt(LateMinutesText)
            : 0;

        CurrentShift.IsCoverShift = IsCoverShift;
        CurrentShift.CoverHours = IsCoverShift
            ? CurrentShift.TotalHours
            : 0.0;
        CurrentShift.ShiftNote = IsCoverShift
            ? (ShiftNote?.Trim() ?? string.Empty)
            : string.Empty;

        CurrentShift.HasOtherPenalty = HasOtherPenalty;
        CurrentShift.OtherPenaltyAmount = HasOtherPenalty
            ? ParseNonNegativeDecimal(OtherPenaltyAmountText)
            : 0m;
        CurrentShift.OtherPenaltyNote = HasOtherPenalty
            ? (OtherPenaltyNote?.Trim() ?? string.Empty)
            : string.Empty;

        OnPropertyChanged(nameof(CurrentShift));
        OnPropertyChanged(nameof(PreviewHasBreak));
        OnPropertyChanged(nameof(PreviewBreakText));
        OnPropertyChanged(nameof(PreviewDurationText));
        OnPropertyChanged(nameof(PreviewRegularWageText));
        OnPropertyChanged(nameof(PreviewHasOt));
        OnPropertyChanged(nameof(PreviewOtText));
        OnPropertyChanged(nameof(PreviewHasLatePenalty));
        OnPropertyChanged(nameof(PreviewLatePenaltyText));
        OnPropertyChanged(nameof(PreviewHasOtherPenalty));
        OnPropertyChanged(nameof(PreviewOtherPenaltyText));
        OnPropertyChanged(nameof(PreviewNetSalaryText));
    }

    private static Color TryParseColor(string? hex)
    {
        try
        {
            return string.IsNullOrWhiteSpace(hex)
                ? Color.FromArgb(Workplace.ColorPalette[0])
                : Color.FromArgb(hex);
        }
        catch
        {
            return Color.FromArgb(Workplace.ColorPalette[0]);
        }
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
}

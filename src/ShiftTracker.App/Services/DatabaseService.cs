using ShiftTracker.App.Models;
using SQLite;

namespace ShiftTracker.App.Services;

public class DatabaseService
{
    public const string DatabaseFileName = "shift_tracker.db3";

    public const SQLiteOpenFlags Flags =
        SQLiteOpenFlags.ReadWrite |
        SQLiteOpenFlags.Create |
        SQLiteOpenFlags.SharedCache;

    private readonly SemaphoreSlim _initLock = new(1, 1);
    private SQLiteAsyncConnection? _database;

    public static string DatabasePath =>
        Path.Combine(FileSystem.AppDataDirectory, DatabaseFileName);

    public async Task InitAsync()
    {
        if (_database is not null)
        {
            return;
        }

        await _initLock.WaitAsync();
        try
        {
            if (_database is not null)
            {
                return;
            }

            _database = new SQLiteAsyncConnection(DatabasePath, Flags);
            await _database.CreateTableAsync<Workplace>();
            await _database.CreateTableAsync<WorkShift>();
            await _database.CreateTableAsync<CoworkerTag>();

            await RunMultiWorkplaceMigrationAsync();
        }
        finally
        {
            _initLock.Release();
        }
    }

    private async Task RunMultiWorkplaceMigrationAsync()
    {
        var workplaces = await _database!.Table<Workplace>().ToListAsync();
        Workplace defaultWorkplace;

        if (workplaces.Count == 0)
        {
            defaultWorkplace = Workplace.CreateDefault();
            await _database.InsertAsync(defaultWorkplace);
        }
        else
        {
            defaultWorkplace = workplaces.FirstOrDefault(w => !w.IsArchived) ?? workplaces[0];
        }

        // Backfill legacy shifts (SQLite ALTER TABLE ADD COLUMN sets numeric/bool columns to 0/false)
        var legacyShifts = await _database
            .Table<WorkShift>()
            .Where(s => s.WorkplaceId == 0)
            .ToListAsync();

        if (legacyShifts.Count > 0)
        {
            foreach (var shift in legacyShifts)
            {
                shift.WorkplaceId = defaultWorkplace.Id;
                shift.IsOtEnabled = true;
                shift.OtThreshold = WorkShift.OtThresholdTime;
                shift.OtMultiplierValue = 2m;
                shift.HolidayRegularMultiplierValue = 2m;
                shift.HolidayOtMultiplierValue = 4m;
                shift.LatePenaltyMode = LatePenaltyMode.PerMinute;
                shift.FreeLateMinutes = WorkShift.FreeLateMinutesThreshold;
                shift.LatePenaltyRate = WorkShift.LatePenaltyPerMinute;
                shift.FixedLatePenalty = 0m;
            }

            await _database.UpdateAllAsync(legacyShifts);
        }

        var legacyTags = await _database
            .Table<CoworkerTag>()
            .Where(t => t.WorkplaceId == 0)
            .ToListAsync();

        if (legacyTags.Count > 0)
        {
            foreach (var tag in legacyTags)
            {
                tag.WorkplaceId = defaultWorkplace.Id;
            }

            await _database.UpdateAllAsync(legacyTags);
        }
    }

    // ================= WORKPLACES CRUD =================

    public async Task<List<Workplace>> GetWorkplacesAsync(bool includeArchived = false)
    {
        await InitAsync();
        var list = await _database!.Table<Workplace>().ToListAsync();

        if (!includeArchived)
        {
            list = list.Where(w => !w.IsArchived).ToList();
        }

        return list
            .OrderBy(w => w.IsArchived)
            .ThenBy(w => w.CreatedAt)
            .ThenBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Workplace?> GetWorkplaceByIdAsync(int id)
    {
        if (id <= 0)
        {
            return null;
        }

        await InitAsync();
        return await _database!
            .Table<Workplace>()
            .Where(w => w.Id == id)
            .FirstOrDefaultAsync();
    }

    public async Task<int> SaveWorkplaceAsync(Workplace workplace)
    {
        ArgumentNullException.ThrowIfNull(workplace);
        await InitAsync();

        workplace.Name = workplace.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(workplace.ColorHex))
        {
            workplace.ColorHex = Workplace.ColorPalette[0];
        }

        if (workplace.DefaultHourlyRate <= 0m)
        {
            workplace.DefaultHourlyRate = WorkShift.DefaultHourlyRate;
        }

        workplace.OtMultiplier = workplace.OtMultiplier > 0m ? workplace.OtMultiplier : 2m;
        workplace.HolidayRegularMultiplier = workplace.HolidayRegularMultiplier > 0m ? workplace.HolidayRegularMultiplier : 2m;
        workplace.HolidayOtMultiplier = workplace.HolidayOtMultiplier > 0m ? workplace.HolidayOtMultiplier : 4m;
        workplace.FreeLateMinutesThreshold = Math.Max(0, workplace.FreeLateMinutesThreshold);
        workplace.LatePenaltyPerMinute = Math.Max(0m, workplace.LatePenaltyPerMinute);
        workplace.FixedLatePenaltyAmount = Math.Max(0m, workplace.FixedLatePenaltyAmount);
        workplace.UpdatedAt = DateTime.Now;

        if (workplace.Id == 0)
        {
            workplace.CreatedAt = DateTime.Now;
            return await _database!.InsertAsync(workplace);
        }

        return await _database!.UpdateAsync(workplace);
    }

    public async Task<int> SetWorkplaceArchivedAsync(int id, bool isArchived)
    {
        var wp = await GetWorkplaceByIdAsync(id);
        if (wp is null)
        {
            return 0;
        }

        wp.IsArchived = isArchived;
        wp.UpdatedAt = DateTime.Now;
        return await _database!.UpdateAsync(wp);
    }

    // ================= SHIFTS CRUD =================

    public async Task<List<WorkShift>> GetAllShiftsAsync(int? workplaceId = null)
    {
        await InitAsync();
        var query = _database!.Table<WorkShift>();
        if (workplaceId.HasValue && workplaceId.Value > 0)
        {
            var id = workplaceId.Value;
            query = query.Where(s => s.WorkplaceId == id);
        }

        var shifts = await query.ToListAsync();
        return shifts
            .OrderByDescending(s => s.ShiftDate)
            .ThenBy(s => s.StartTime)
            .ToList();
    }

    public async Task<WorkShift?> GetShiftByIdAsync(int id)
    {
        await InitAsync();
        return await _database!
            .Table<WorkShift>()
            .Where(s => s.Id == id)
            .FirstOrDefaultAsync();
    }

    public async Task<List<WorkShift>> GetShiftsByDateAsync(DateTime date, int? workplaceId = null)
    {
        var targetDate = date.Date;
        return await GetShiftsByDateRangeAsync(targetDate, targetDate, workplaceId);
    }

    public async Task<List<WorkShift>> GetShiftsByDateRangeAsync(DateTime startDate, DateTime endDate, int? workplaceId = null)
    {
        await InitAsync();

        var fromDate = startDate.Date;
        var toDate = endDate.Date.AddDays(1).AddTicks(-1);

        var query = _database!
            .Table<WorkShift>()
            .Where(s => s.ShiftDate >= fromDate && s.ShiftDate <= toDate);

        if (workplaceId.HasValue && workplaceId.Value > 0)
        {
            var id = workplaceId.Value;
            query = query.Where(s => s.WorkplaceId == id);
        }

        var shifts = await query.ToListAsync();

        return shifts
            .OrderBy(s => s.ShiftDate)
            .ThenBy(s => s.StartTime)
            .ToList();
    }

    public async Task<List<WorkShift>> GetShiftsByMonthAsync(int year, int month, int? workplaceId = null)
    {
        var firstDayOfMonth = new DateTime(year, month, 1);
        var lastDayOfMonth = firstDayOfMonth.AddMonths(1).AddDays(-1);
        return await GetShiftsByDateRangeAsync(firstDayOfMonth, lastDayOfMonth, workplaceId);
    }

    public async Task<List<(WorkShift Shift, string WorkplaceName, string OverlapText)>> FindOverlappingShiftsAsync(
        DateTime date,
        IEnumerable<(TimeSpan Start, TimeSpan End)> candidateSlots,
        int excludeShiftId = 0)
    {
        var candidateIntervals = candidateSlots
            .Select(ToMinuteInterval)
            .Where(i => i.End > i.Start)
            .ToList();

        if (candidateIntervals.Count == 0)
        {
            return [];
        }

        var sameDayShifts = await GetShiftsByDateAsync(date.Date, workplaceId: null);
        if (sameDayShifts.Count == 0)
        {
            return [];
        }

        var workplaces = await GetWorkplacesAsync(includeArchived: true);
        var wpMap = workplaces.ToDictionary(w => w.Id, w => w.Name);

        var overlaps = new List<(WorkShift Shift, string WorkplaceName, string OverlapText)>();

        foreach (var existing in sameDayShifts)
        {
            if (excludeShiftId > 0 && existing.Id == excludeShiftId)
            {
                continue;
            }

            var existingSlots = ShiftTimeSlot.ParseSlots(existing.TimeSlotsText, existing.StartTime, existing.EndTime);
            var existingIntervals = existingSlots
                .Select(ToMinuteInterval)
                .Where(i => i.End > i.Start)
                .ToList();

            var hasOverlap = candidateIntervals.Any(cand =>
                existingIntervals.Any(ext => cand.Start < ext.End && ext.Start < cand.End));

            if (hasOverlap)
            {
                var wpName = wpMap.TryGetValue(existing.WorkplaceId, out var name)
                    ? name
                    : "Nơi làm khác";
                overlaps.Add((existing, wpName, existing.TimeRangeFormatted));
            }
        }

        return overlaps;
    }

    private static (double Start, double End) ToMinuteInterval((TimeSpan Start, TimeSpan End) slot)
    {
        var startMin = slot.Start.TotalMinutes;
        var endMin = slot.End < slot.Start
            ? slot.End.Add(TimeSpan.FromDays(1)).TotalMinutes
            : slot.End.TotalMinutes;
        return (startMin, endMin);
    }

    public async Task<int> AddShiftAsync(WorkShift shift)
    {
        ArgumentNullException.ThrowIfNull(shift);
        await InitAsync();

        NormalizeShiftBeforeSave(shift);
        shift.CreatedAt = DateTime.Now;
        shift.UpdatedAt = DateTime.Now;

        var result = await _database!.InsertAsync(shift);
        await EnsureCoworkerTagsExistAsync(shift.CoworkerList, shift.WorkplaceId);
        NotifyWidget();
        return result;
    }

    public async Task<int> UpdateShiftAsync(WorkShift shift)
    {
        ArgumentNullException.ThrowIfNull(shift);
        await InitAsync();

        NormalizeShiftBeforeSave(shift);
        shift.UpdatedAt = DateTime.Now;

        var result = await _database!.UpdateAsync(shift);
        await EnsureCoworkerTagsExistAsync(shift.CoworkerList, shift.WorkplaceId);
        NotifyWidget();
        return result;
    }

    public async Task<int> SaveShiftAsync(WorkShift shift)
    {
        ArgumentNullException.ThrowIfNull(shift);
        return shift.Id == 0
            ? await AddShiftAsync(shift)
            : await UpdateShiftAsync(shift);
    }

    public async Task<int> DeleteShiftAsync(WorkShift shift)
    {
        ArgumentNullException.ThrowIfNull(shift);
        await InitAsync();
        var deleted = await _database!.DeleteAsync(shift);
        NotifyWidget();
        return deleted;
    }

    public async Task<int> DeleteShiftByIdAsync(int id)
    {
        await InitAsync();
        var deleted = await _database!.DeleteAsync<WorkShift>(id);
        NotifyWidget();
        return deleted;
    }

    // ================= COWORKER TAGS CRUD =================

    public async Task<List<CoworkerTag>> GetAllTagsAsync(int? workplaceId = null)
    {
        await InitAsync();
        var query = _database!.Table<CoworkerTag>();
        if (workplaceId.HasValue && workplaceId.Value > 0)
        {
            var id = workplaceId.Value;
            query = query.Where(t => t.WorkplaceId == id);
        }

        var tags = await query.ToListAsync();
        return tags
            .OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<CoworkerTag?> AddTagAsync(string name, int workplaceId = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        await InitAsync();
        var trimmed = name.Trim();

        var existingTags = await _database!
            .Table<CoworkerTag>()
            .Where(t => t.WorkplaceId == workplaceId)
            .ToListAsync();

        var existing = existingTags.FirstOrDefault(t =>
            string.Equals(t.Name, trimmed, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return existing;
        }

        var newTag = new CoworkerTag
        {
            WorkplaceId = workplaceId,
            Name = trimmed,
            CreatedAt = DateTime.Now
        };

        await _database.InsertAsync(newTag);
        return newTag;
    }

    public async Task<int> DeleteTagAsync(int id)
    {
        await InitAsync();
        return await _database!.DeleteAsync<CoworkerTag>(id);
    }

    private async Task EnsureCoworkerTagsExistAsync(IEnumerable<string> names, int workplaceId)
    {
        foreach (var name in names)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                await AddTagAsync(name, workplaceId);
            }
        }
    }

    private static void NotifyWidget()
    {
#if ANDROID
        ShiftTracker.App.Platforms.Android.WidgetUpdateHelper.UpdateWidget(global::Android.App.Application.Context);
#endif
    }

    private static void NormalizeShiftBeforeSave(WorkShift shift)
    {
        shift.ShiftDate = shift.ShiftDate.Date;

        var parsedSlots = ShiftTimeSlot.ParseSlots(shift.TimeSlotsText, shift.StartTime, shift.EndTime);
        shift.StartTime = parsedSlots[0].Start;
        shift.EndTime = parsedSlots[0].End;
        shift.TimeSlotsText = ShiftTimeSlot.SerializeSlots(parsedSlots);
        shift.ShiftType = shift.TimeSlotsText;

        shift.CoworkersText = string.Join(", ", shift.CoworkerList);

        if (!shift.HasLate)
        {
            shift.LateMinutes = 0;
        }
        else
        {
            shift.LateMinutes = Math.Max(0, shift.LateMinutes);
        }

        if (!shift.IsCoverShift)
        {
            shift.CoverHours = 0.0;
            shift.ShiftNote = string.Empty;
        }
        else
        {
            shift.CoverHours = shift.TotalHours;
            shift.ShiftNote = shift.ShiftNote?.Trim() ?? string.Empty;
        }

        if (shift.HourlyRate <= 0m)
        {
            shift.HourlyRate = WorkShift.DefaultHourlyRate;
        }

        shift.OtMultiplierValue = shift.OtMultiplierValue > 0m ? shift.OtMultiplierValue : 2m;
        shift.HolidayRegularMultiplierValue = shift.HolidayRegularMultiplierValue > 0m ? shift.HolidayRegularMultiplierValue : 2m;
        shift.HolidayOtMultiplierValue = shift.HolidayOtMultiplierValue > 0m ? shift.HolidayOtMultiplierValue : 4m;
        shift.FreeLateMinutes = Math.Max(0, shift.FreeLateMinutes);
        shift.LatePenaltyRate = Math.Max(0m, shift.LatePenaltyRate);
        shift.FixedLatePenalty = Math.Max(0m, shift.FixedLatePenalty);

        if (!shift.HasOtherPenalty)
        {
            shift.OtherPenaltyAmount = 0m;
            shift.OtherPenaltyNote = string.Empty;
        }
        else
        {
            shift.OtherPenaltyAmount = Math.Max(0m, shift.OtherPenaltyAmount);
            shift.OtherPenaltyNote = shift.OtherPenaltyNote?.Trim() ?? string.Empty;
        }
    }
}

using System.Globalization;
using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Widget;
using ShiftTracker.App.Models;
using ShiftTracker.App.Services;
using SQLite;

namespace ShiftTracker.App.Platforms.Android;

[BroadcastReceiver(
    Name = "com.companyname.shifttracker.app.ShiftWidgetProvider",
    Label = "Lịch ca làm tuần",
    Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate, ShiftWidgetProvider.ActionMidnightSync])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/shift_widget_info")]
public class ShiftWidgetProvider : AppWidgetProvider
{
    public const string ActionMidnightSync = "com.companyname.shifttracker.app.ACTION_MIDNIGHT_SYNC";

    private const int MidnightRequestCode = 7001;

    private static readonly string[] DayShortNames = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];

    private static readonly int[] HeadIds =
    [
        Resource.Id.day_head_0,
        Resource.Id.day_head_1,
        Resource.Id.day_head_2,
        Resource.Id.day_head_3,
        Resource.Id.day_head_4,
        Resource.Id.day_head_5,
        Resource.Id.day_head_6
    ];

    private static readonly int[] DowTextViewIds =
    [
        Resource.Id.day_dow_0,
        Resource.Id.day_dow_1,
        Resource.Id.day_dow_2,
        Resource.Id.day_dow_3,
        Resource.Id.day_dow_4,
        Resource.Id.day_dow_5,
        Resource.Id.day_dow_6
    ];

    private static readonly int[] DateTextViewIds =
    [
        Resource.Id.day_date_0,
        Resource.Id.day_date_1,
        Resource.Id.day_date_2,
        Resource.Id.day_date_3,
        Resource.Id.day_date_4,
        Resource.Id.day_date_5,
        Resource.Id.day_date_6
    ];

    private static readonly int[] OffTextViewIds =
    [
        Resource.Id.day_off_0,
        Resource.Id.day_off_1,
        Resource.Id.day_off_2,
        Resource.Id.day_off_3,
        Resource.Id.day_off_4,
        Resource.Id.day_off_5,
        Resource.Id.day_off_6
    ];

    private static readonly int[] InfoContainerIds =
    [
        Resource.Id.day_info_0,
        Resource.Id.day_info_1,
        Resource.Id.day_info_2,
        Resource.Id.day_info_3,
        Resource.Id.day_info_4,
        Resource.Id.day_info_5,
        Resource.Id.day_info_6
    ];

    private static readonly int[] TimeTagIds =
    [
        Resource.Id.day_time_0,
        Resource.Id.day_time_1,
        Resource.Id.day_time_2,
        Resource.Id.day_time_3,
        Resource.Id.day_time_4,
        Resource.Id.day_time_5,
        Resource.Id.day_time_6
    ];

    private static readonly int[] WorkplaceTagIds =
    [
        Resource.Id.day_workplace_0,
        Resource.Id.day_workplace_1,
        Resource.Id.day_workplace_2,
        Resource.Id.day_workplace_3,
        Resource.Id.day_workplace_4,
        Resource.Id.day_workplace_5,
        Resource.Id.day_workplace_6
    ];

    private static readonly int[] RoleTagIds =
    [
        Resource.Id.day_role_0,
        Resource.Id.day_role_1,
        Resource.Id.day_role_2,
        Resource.Id.day_role_3,
        Resource.Id.day_role_4,
        Resource.Id.day_role_5,
        Resource.Id.day_role_6
    ];

    private static readonly int[] CoworkerTagIds =
    [
        Resource.Id.day_coworker_0,
        Resource.Id.day_coworker_1,
        Resource.Id.day_coworker_2,
        Resource.Id.day_coworker_3,
        Resource.Id.day_coworker_4,
        Resource.Id.day_coworker_5,
        Resource.Id.day_coworker_6
    ];

    private static readonly int[] BreakTagIds =
    [
        Resource.Id.day_break_0,
        Resource.Id.day_break_1,
        Resource.Id.day_break_2,
        Resource.Id.day_break_3,
        Resource.Id.day_break_4,
        Resource.Id.day_break_5,
        Resource.Id.day_break_6
    ];

    public override void OnEnabled(Context? context)
    {
        base.OnEnabled(context);
        ScheduleMidnightAlarm(context);
    }

    public override void OnDisabled(Context? context)
    {
        base.OnDisabled(context);
        CancelMidnightAlarm(context);
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        base.OnReceive(context, intent);

        if (context is null || intent?.Action != ActionMidnightSync)
        {
            return;
        }

        try
        {
            var manager = AppWidgetManager.GetInstance(context);
            var ids = manager?.GetAppWidgetIds(new ComponentName(context, Java.Lang.Class.FromType(typeof(ShiftWidgetProvider))));
            if (manager is not null && ids is { Length: > 0 })
            {
                OnUpdate(context, manager, ids);
            }
        }
        catch
        {
            // Widget refresh must never crash the host process.
        }
        finally
        {
            ScheduleMidnightAlarm(context);
        }
    }

    /// <summary>
    /// Schedules a one-shot alarm for 00:00:01 of the next day; re-armed after each trigger.
    /// </summary>
    public static void ScheduleMidnightAlarm(Context? context)
    {
        if (context is null)
        {
            return;
        }

        try
        {
            var alarmManager = context.GetSystemService(Context.AlarmService) as AlarmManager;
            var pendingIntent = CreateMidnightPendingIntent(context, PendingIntentFlags.UpdateCurrent);
            if (alarmManager is null || pendingIntent is null)
            {
                return;
            }

            var nextMidnight = DateTime.Today.AddDays(1).AddSeconds(1);
            var delayMs = Math.Max(1000L, (long)(nextMidnight - DateTime.Now).TotalMilliseconds);
            var triggerAtMs = Java.Lang.JavaSystem.CurrentTimeMillis() + delayMs;

            if (!OperatingSystem.IsAndroidVersionAtLeast(31) || alarmManager.CanScheduleExactAlarms())
            {
                alarmManager.SetExactAndAllowWhileIdle(AlarmType.Rtc, triggerAtMs, pendingIntent);
            }
            else
            {
                alarmManager.SetAndAllowWhileIdle(AlarmType.Rtc, triggerAtMs, pendingIntent);
            }
        }
        catch
        {
            // Scheduling is best-effort (e.g. exact-alarm permission revoked).
        }
    }

    public static void CancelMidnightAlarm(Context? context)
    {
        if (context is null)
        {
            return;
        }

        try
        {
            var alarmManager = context.GetSystemService(Context.AlarmService) as AlarmManager;
            var pendingIntent = CreateMidnightPendingIntent(context, PendingIntentFlags.NoCreate);
            if (alarmManager is not null && pendingIntent is not null)
            {
                alarmManager.Cancel(pendingIntent);
                pendingIntent.Cancel();
            }
        }
        catch
        {
            // Ignore.
        }
    }

    private static PendingIntent? CreateMidnightPendingIntent(Context context, PendingIntentFlags extraFlags)
    {
        var intent = new Intent(context, typeof(ShiftWidgetProvider));
        intent.SetAction(ActionMidnightSync);
        return PendingIntent.GetBroadcast(context, MidnightRequestCode, intent, extraFlags | PendingIntentFlags.Immutable);
    }

    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        if (context is null || appWidgetManager is null || appWidgetIds is null || appWidgetIds.Length == 0)
        {
            return;
        }

        ScheduleMidnightAlarm(context);

        var today = DateTime.Today;
        var diffToMonday = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var monday = today.AddDays(-diffToMonday).Date;
        var sunday = monday.AddDays(6).Date;

        var (shifts, allWorkplaceNames) = LoadWeekDataFromDatabase(context, monday, sunday);
        var prefs = context.GetSharedPreferences($"{context.PackageName}_preferences", FileCreationMode.Private);
        var bgHex = GetWidgetColor(prefs, WidgetThemeService.KeyBg, WidgetThemeService.DefaultBg);
        var dayHex = GetWidgetColor(prefs, WidgetThemeService.KeyDay, WidgetThemeService.DefaultDay);
        var timeHex = GetWidgetColor(prefs, WidgetThemeService.KeyTime, WidgetThemeService.DefaultTime);
        var workplaceHex = GetWidgetColor(prefs, WidgetThemeService.KeyWorkplace, WidgetThemeService.DefaultWorkplace);
        var roleHex = GetWidgetColor(prefs, WidgetThemeService.KeyRole, WidgetThemeService.DefaultRole);
        var coworkerHex = GetWidgetColor(prefs, WidgetThemeService.KeyCoworker, WidgetThemeService.DefaultCoworker);
        var breakHex = GetWidgetColor(prefs, WidgetThemeService.KeyBreak, WidgetThemeService.DefaultBreak);

        var headerTitle = $"Lịch tuần ({monday:dd/MM} - {sunday:dd/MM})";

        foreach (var widgetId in appWidgetIds)
        {
            var views = new RemoteViews(context.PackageName, Resource.Layout.shift_widget_layout);
            ApplyRoundedTint(views, Resource.Id.widget_root, Resource.Drawable.widget_root_base, bgHex);
            views.SetTextViewText(Resource.Id.widget_week_title, headerTitle);
            views.SetTextColor(
                Resource.Id.widget_week_title,
                global::Android.Graphics.Color.ParseColor(WidgetThemeService.ComputeContrastingTextHex(bgHex)));

            for (var i = 0; i < 7; i++)
            {
                var date = monday.AddDays(i);
                var dayShifts = shifts
                    .Where(s => s.ShiftDate.Date == date)
                    .OrderBy(s => s.StartTime)
                    .ToList();

                views.SetTextViewText(DowTextViewIds[i], DayShortNames[i]);
                views.SetTextViewText(DateTextViewIds[i], date.ToString("dd/MM", CultureInfo.InvariantCulture));

                var isHighlighted = date == today || dayShifts.Count > 0;
                if (isHighlighted)
                {
                    ApplyRoundedTint(views, HeadIds[i], Resource.Drawable.widget_day_base, dayHex);
                    var dayTextColor = global::Android.Graphics.Color.ParseColor(WidgetThemeService.ComputeContrastingTextHex(dayHex));
                    views.SetTextColor(DowTextViewIds[i], dayTextColor);
                    views.SetTextColor(DateTextViewIds[i], dayTextColor);
                }
                else
                {
                    views.SetInt(HeadIds[i], "setBackgroundResource", Resource.Drawable.widget_day_idle_bg);
                    if (OperatingSystem.IsAndroidVersionAtLeast(31))
                    {
                        views.SetColorStateList(HeadIds[i], "setBackgroundTintList", null);
                    }

                    views.SetTextColor(DowTextViewIds[i], global::Android.Graphics.Color.ParseColor("#4A3539"));
                    views.SetTextColor(DateTextViewIds[i], global::Android.Graphics.Color.ParseColor("#7A5C63"));
                }

                if (dayShifts.Count > 0)
                {
                    views.SetViewVisibility(OffTextViewIds[i], global::Android.Views.ViewStates.Gone);
                    views.SetViewVisibility(InfoContainerIds[i], global::Android.Views.ViewStates.Visible);

                    var timeText = string.Join(", ", dayShifts.Select(s => s.TimeRangeFormatted));
                    views.SetTextViewText(TimeTagIds[i], timeText);
                    ApplyTagColors(views, TimeTagIds[i], Resource.Drawable.widget_pill_base, timeHex);

                    var wpNames = dayShifts
                        .Select(s => allWorkplaceNames.TryGetValue(s.WorkplaceId, out var wpName) ? wpName : string.Empty)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (wpNames.Count > 0)
                    {
                        views.SetTextViewText(WorkplaceTagIds[i], string.Join(", ", wpNames));
                        ApplyTagColors(views, WorkplaceTagIds[i], Resource.Drawable.widget_pill_base, workplaceHex);
                        views.SetViewVisibility(WorkplaceTagIds[i], global::Android.Views.ViewStates.Visible);
                    }
                    else
                    {
                        views.SetViewVisibility(WorkplaceTagIds[i], global::Android.Views.ViewStates.Gone);
                    }

                    var roles = dayShifts
                        .Select(s => s.ShiftRole?.Trim() ?? string.Empty)
                        .Where(r => !string.IsNullOrWhiteSpace(r))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (roles.Count > 0)
                    {
                        views.SetTextViewText(RoleTagIds[i], string.Join(", ", roles));
                        ApplyTagColors(views, RoleTagIds[i], Resource.Drawable.widget_pill_base, roleHex);
                        views.SetViewVisibility(RoleTagIds[i], global::Android.Views.ViewStates.Visible);
                    }
                    else
                    {
                        views.SetViewVisibility(RoleTagIds[i], global::Android.Views.ViewStates.Gone);
                    }

                    var coworkers = dayShifts
                        .SelectMany(s => s.CoworkerList)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    views.SetTextViewText(
                        CoworkerTagIds[i],
                        coworkers.Count > 0 ? string.Join(", ", coworkers) : "Một mình");
                    ApplyTagColors(views, CoworkerTagIds[i], Resource.Drawable.widget_pill_base, coworkerHex);

                    var totalBreakMins = dayShifts.Sum(s => s.EffectiveUnpaidBreakMinutes);
                    if (totalBreakMins > 0)
                    {
                        var bh = totalBreakMins / 60;
                        var bm = totalBreakMins % 60;
                        var breakLabel = bh > 0 && bm > 0
                            ? $"{bh}h{bm}p"
                            : bh > 0 ? $"{bh}h" : $"{bm}p";
                        views.SetTextViewText(BreakTagIds[i], $"Nghỉ trưa {breakLabel}");
                        ApplyTagColors(views, BreakTagIds[i], Resource.Drawable.widget_pill_base, breakHex);
                        views.SetViewVisibility(BreakTagIds[i], global::Android.Views.ViewStates.Visible);
                    }
                    else
                    {
                        views.SetViewVisibility(BreakTagIds[i], global::Android.Views.ViewStates.Gone);
                    }
                }
                else
                {
                    views.SetTextViewText(OffTextViewIds[i], "Nghỉ");
                    views.SetViewVisibility(OffTextViewIds[i], global::Android.Views.ViewStates.Visible);
                    views.SetViewVisibility(InfoContainerIds[i], global::Android.Views.ViewStates.Gone);
                }
            }

            var launchIntent = context.PackageManager?.GetLaunchIntentForPackage(context.PackageName ?? string.Empty);
            if (launchIntent is not null)
            {
                var pendingIntent = PendingIntent.GetActivity(
                    context,
                    0,
                    launchIntent,
                    PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
                views.SetOnClickPendingIntent(Resource.Id.widget_root, pendingIntent);
            }

            appWidgetManager.UpdateAppWidget(widgetId, views);
        }
    }

    private static string GetWidgetColor(ISharedPreferences? prefs, string key, string fallback)
    {
        var saved = prefs?.GetString(key, fallback);
        return WidgetThemeService.TryNormalizeHex(saved, out var normalized)
            ? normalized
            : fallback;
    }

    private static void ApplyRoundedTint(RemoteViews views, int viewId, int baseDrawableRes, string bgHex)
    {
        var bgColor = global::Android.Graphics.Color.ParseColor(bgHex);
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            views.SetInt(viewId, "setBackgroundResource", baseDrawableRes);
            views.SetColorStateList(
                viewId,
                "setBackgroundTintList",
                global::Android.Content.Res.ColorStateList.ValueOf(bgColor));
        }
        else
        {
            views.SetInt(viewId, "setBackgroundColor", bgColor.ToArgb());
        }
    }

    private static void ApplyTagColors(RemoteViews views, int textViewId, int baseDrawableRes, string bgHex)
    {
        ApplyRoundedTint(views, textViewId, baseDrawableRes, bgHex);
        var textHex = WidgetThemeService.ComputeContrastingTextHex(bgHex);
        views.SetTextColor(textViewId, global::Android.Graphics.Color.ParseColor(textHex));
    }

    private static (
        List<WorkShift> Shifts,
        Dictionary<int, string> AllWorkplaceNames) LoadWeekDataFromDatabase(
        Context context,
        DateTime startDate,
        DateTime endDate)
    {
        try
        {
            var filesDir = context.FilesDir?.AbsolutePath;
            var dbPath = !string.IsNullOrWhiteSpace(filesDir)
                ? Path.Combine(filesDir, DatabaseService.DatabaseFileName)
                : DatabaseService.DatabasePath;

            if (!File.Exists(dbPath))
            {
                return ([], []);
            }

            using var conn = new SQLiteConnection(dbPath, DatabaseService.Flags);
            conn.CreateTable<Workplace>();
            conn.CreateTable<WorkShift>();

            var allWorkplaceNames = conn.Table<Workplace>()
                .ToList()
                .ToDictionary(w => w.Id, w => w.Name?.Trim() ?? string.Empty);

            var from = startDate.Date;
            var to = endDate.Date.AddDays(1).AddTicks(-1);

            var shifts = conn.Table<WorkShift>()
                .Where(s => s.ShiftDate >= from && s.ShiftDate <= to)
                .ToList();

            return (shifts, allWorkplaceNames);
        }
        catch
        {
            return ([], []);
        }
    }
}


using System.Globalization;
using System.Text.RegularExpressions;

namespace ShiftTracker.App.Services;

public class WidgetThemeService
{
    public const string KeyBg = "widget_color_bg";
    public const string KeyDay = "widget_color_day";
    public const string KeyTime = "widget_color_time";
    public const string KeyWorkplace = "widget_color_workplace";
    public const string KeyRole = "widget_color_role";
    public const string KeyCoworker = "widget_color_coworker";
    public const string KeyBreak = "widget_color_break";

    public const string DefaultBg = "#FFF5F7";
    public const string DefaultDay = "#FFDDE4";
    public const string DefaultTime = "#FCE4EC";
    public const string DefaultWorkplace = "#EDE7F6";
    public const string DefaultRole = "#FFF3E0";
    public const string DefaultCoworker = "#FFFFFF";
    public const string DefaultBreak = "#F5ECEF";

    private static readonly Regex HexRegex = new(
        @"^#?(?:[0-9a-fA-F]{6})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static IReadOnlyList<(string Key, string Label, string DefaultHex)> PartDefinitions { get; } =
    [
        (KeyBg, "Nền widget", DefaultBg),
        (KeyDay, "Ô ngày / Thứ", DefaultDay),
        (KeyTime, "Tag Ca làm", DefaultTime),
        (KeyWorkplace, "Tag Nơi làm", DefaultWorkplace),
        (KeyRole, "Tag Vị trí", DefaultRole),
        (KeyCoworker, "Tag Đồng nghiệp", DefaultCoworker),
        (KeyBreak, "Tag Nghỉ trưa", DefaultBreak)
    ];

    public static IReadOnlyList<(string Name, string Hex)> PresetSwatches { get; } =
    [
        ("Hồng phấn", "#FFF5F7"),
        ("Hồng pastel", "#FFDDE4"),
        ("Hồng dâu", "#FCE4EC"),
        ("Tím oải hương", "#EDE7F6"),
        ("Cam đào", "#FFF3E0"),
        ("Xanh bạc hà", "#E0F2F1"),
        ("Xanh trời", "#E3F2FD"),
        ("Vàng kem", "#FFFDE7"),
        ("Trắng", "#FFFFFF"),
        ("Xám hồng", "#F5ECEF"),
        ("Đỏ rượu", "#800020"),
        ("Đen khói", "#1F2430")
    ];

    public string GetHex(string key, string fallback)
    {
        var saved = Preferences.Default.Get(key, fallback);
        return TryNormalizeHex(saved, out var normalized)
            ? normalized
            : (TryNormalizeHex(fallback, out var validFallback) ? validFallback : DefaultBg);
    }

    public void SetHex(string key, string hex)
    {
        if (!TryNormalizeHex(hex, out var normalized))
        {
            return;
        }

        Preferences.Default.Set(key, normalized);
        NotifyWidgetChanged();
    }

    public void ResetAll()
    {
        foreach (var (key, _, _) in PartDefinitions)
        {
            Preferences.Default.Remove(key);
        }

        NotifyWidgetChanged();
    }

    public static bool TryNormalizeHex(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (!HexRegex.IsMatch(trimmed))
        {
            return false;
        }

        normalized = trimmed.StartsWith('#')
            ? trimmed.ToUpperInvariant()
            : $"#{trimmed.ToUpperInvariant()}";
        return true;
    }

    public static string ComputeContrastingTextHex(string bgHex)
    {
        if (!TryNormalizeHex(bgHex, out var normalized))
        {
            return "#4A3539";
        }

        var r = int.Parse(normalized.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var g = int.Parse(normalized.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var b = int.Parse(normalized.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        var luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
        if (luminance < 0.52)
        {
            return "#FFFFFF";
        }

        var spread = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
        if (spread < 24)
        {
            return "#4A3539";
        }

        var dr = Math.Clamp((int)Math.Round(r * 0.38), 0, 255);
        var dg = Math.Clamp((int)Math.Round(g * 0.38), 0, 255);
        var db = Math.Clamp((int)Math.Round(b * 0.38), 0, 255);
        return $"#{dr:X2}{dg:X2}{db:X2}";
    }

    public static void NotifyWidgetChanged()
    {
#if ANDROID
        ShiftTracker.App.Platforms.Android.WidgetUpdateHelper.UpdateWidget(global::Android.App.Application.Context);
#endif
    }
}

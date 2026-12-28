using System.Globalization;
using SQLite;

namespace ShiftTracker.App.Models;

public enum LatePenaltyMode
{
    None = 0,
    PerMinute = 1,
    FixedPerOccurrence = 2
}

[Table("workplaces")]
public class Workplace
{
    public static readonly IReadOnlyList<string> ColorPalette =
    [
        "#7C3AED",
        "#2563EB",
        "#059669",
        "#D97706",
        "#DC2626",
        "#DB2777",
        "#0891B2",
        "#4F46E5"
    ];

    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string ColorHex { get; set; } = "#7C3AED";

    public bool IsArchived { get; set; }

    public decimal DefaultHourlyRate { get; set; } = WorkShift.DefaultHourlyRate;

    public bool IsOtEnabled { get; set; } = true;

    public TimeSpan OtThresholdTime { get; set; } = WorkShift.OtThresholdTime;

    public decimal OtMultiplier { get; set; } = 2m;

    public bool IsHolidayEnabled { get; set; } = true;

    public decimal HolidayRegularMultiplier { get; set; } = 2m;

    public decimal HolidayOtMultiplier { get; set; } = 4m;

    public LatePenaltyMode LatePenaltyMode { get; set; } = LatePenaltyMode.PerMinute;

    public int FreeLateMinutesThreshold { get; set; } = WorkShift.FreeLateMinutesThreshold;

    public decimal LatePenaltyPerMinute { get; set; } = WorkShift.LatePenaltyPerMinute;

    public decimal FixedLatePenaltyAmount { get; set; } = 20_000m;

    public TimeSpan FirstPresetStart { get; set; } = WorkShift.FirstPresetStart;

    public TimeSpan FirstPresetEnd { get; set; } = WorkShift.FirstPresetEnd;

    public TimeSpan SecondPresetStart { get; set; } = WorkShift.SecondPresetStart;

    public TimeSpan SecondPresetEnd { get; set; } = WorkShift.SecondPresetEnd;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    [Ignore]
    public string RuleSummaryText
    {
        get
        {
            var parts = new List<string>
            {
                $"{WorkShift.FormatCurrencyK(DefaultHourlyRate)}/h"
            };

            if (IsOtEnabled)
            {
                var otMult = OtMultiplier.ToString("0.#", CultureInfo.InvariantCulture);
                parts.Add($"OT sau {OtThresholdTime:hh\\:mm} (x{otMult})");
            }
            else
            {
                parts.Add("Không OT");
            }

            parts.Add(LatePenaltyMode switch
            {
                LatePenaltyMode.None => "Không phạt trễ",
                LatePenaltyMode.FixedPerOccurrence => FreeLateMinutesThreshold > 0
                    ? $"Trễ >{FreeLateMinutesThreshold}p phạt {WorkShift.FormatCurrencyK(FixedLatePenaltyAmount)}/lần"
                    : $"Phạt trễ {WorkShift.FormatCurrencyK(FixedLatePenaltyAmount)}/lần",
                _ => FreeLateMinutesThreshold > 0
                    ? $"Trễ >{FreeLateMinutesThreshold}p phạt {WorkShift.FormatCurrencyK(LatePenaltyPerMinute)}/p"
                    : $"Phạt trễ {WorkShift.FormatCurrencyK(LatePenaltyPerMinute)}/p"
            });

            return string.Join(" • ", parts);
        }
    }

    public static Workplace CreateDefault() => new()
    {
        Name = "Nơi làm mặc định",
        ColorHex = ColorPalette[0],
        IsArchived = false,
        DefaultHourlyRate = WorkShift.DefaultHourlyRate,
        IsOtEnabled = true,
        OtThresholdTime = WorkShift.OtThresholdTime,
        OtMultiplier = 2m,
        IsHolidayEnabled = true,
        HolidayRegularMultiplier = 2m,
        HolidayOtMultiplier = 4m,
        LatePenaltyMode = LatePenaltyMode.PerMinute,
        FreeLateMinutesThreshold = WorkShift.FreeLateMinutesThreshold,
        LatePenaltyPerMinute = WorkShift.LatePenaltyPerMinute,
        FixedLatePenaltyAmount = 20_000m,
        FirstPresetStart = WorkShift.FirstPresetStart,
        FirstPresetEnd = WorkShift.FirstPresetEnd,
        SecondPresetStart = WorkShift.SecondPresetStart,
        SecondPresetEnd = WorkShift.SecondPresetEnd,
        CreatedAt = DateTime.Now,
        UpdatedAt = DateTime.Now
    };
}

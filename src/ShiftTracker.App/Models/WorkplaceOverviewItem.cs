using CommunityToolkit.Mvvm.Input;

namespace ShiftTracker.App.Models;

public class WorkplaceOverviewItem
{
    public Workplace Workplace { get; set; } = new();

    public int WorkDaysCount { get; set; }

    public int ShiftCount { get; set; }

    public double TotalHours { get; set; }

    public decimal NetSalary { get; set; }

    public bool IsArchived => Workplace.IsArchived;

    public string Name => Workplace.Name;

    public string ColorHex => string.IsNullOrWhiteSpace(Workplace.ColorHex)
        ? Workplace.ColorPalette[0]
        : Workplace.ColorHex;

    public Color ColorValue
    {
        get
        {
            try
            {
                return Color.FromArgb(ColorHex);
            }
            catch
            {
                return Color.FromArgb(Workplace.ColorPalette[0]);
            }
        }
    }

    public string RuleSummaryText => Workplace.RuleSummaryText;

    public string StatsSummaryText =>
        $"{WorkDaysCount} ngày • {ShiftCount} ca • {TotalHours:0.#}h";

    public string NetSalaryFormatted =>
        WorkShift.FormatCurrencyK(NetSalary);

    public IAsyncRelayCommand<WorkplaceOverviewItem>? OpenCommand { get; set; }

    public IAsyncRelayCommand<WorkplaceOverviewItem>? EditCommand { get; set; }

    public IAsyncRelayCommand<WorkplaceOverviewItem>? RestoreCommand { get; set; }
}

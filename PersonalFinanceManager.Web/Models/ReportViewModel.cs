using Microsoft.AspNetCore.Mvc.Rendering;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Web.Models;

// The Reports page (D-80): the chosen period and wallet, the totals, and the expenses by category
public class ReportViewModel
{
    public ReportPeriod Period { get; set; } = null!;
    public int? WalletId { get; set; }
    public List<SelectListItem> Wallets { get; set; } = [];

    public CategoryReport Report { get; set; } = null!;

    // The doughnut's slices; with many categories the smallest are joined (ReportCalculator.ChartSlices)
    public List<CategoryShare> Slices { get; set; } = [];

    // "Income vs. expenses": 6 months (D-86)
    public List<MonthSummary> Months { get; set; } = [];

    // "Balance over time": the month before those 6 (starting point) and the 6 months
    public List<MonthBalance> Balances { get; set; } = [];

    // First of the 6 months the monthly cards cover; Months and Balances may start later, at the first transaction
    public DateOnly FirstMonth { get; set; }

    // "May – Oct 2026", or "Nov 2025 – Apr 2026" across a new year
    public string MonthsLabel
    {
        get
        {
            var last = FirstMonth.AddMonths(ReportCalculator.MonthCount - 1);
            return FirstMonth.Year == last.Year ? $"{FirstMonth:MMM} – {last:MMM yyyy}" : $"{FirstMonth:MMM yyyy} – {last:MMM yyyy}";
        }
    }

    // Colours of the monthly charts, from the design: income solid green, expenses red with light
    // diagonal stripes. The stripes matter: plain green and red look alike to red-blind people
    // (validator: ΔE 3.4); with the stripes the expense bars read lighter (ΔE 15.4) (D-86)
    public const string IncomeColor = "#0B6E4F";
    public const string ExpenseColor = "#C8553D";
    public const string ExpenseStripeColor = "#F6D3CA";

    // The design's category colours, in this fixed order: biggest category first (D-81).
    // Checked with a colour-blindness validator: neighbours stay distinguishable for all three
    // kinds of colour blindness; the lighter ones are below 3:1 contrast on white, so every
    // number is also in the table next to the chart.
    public static readonly string[] SliceColors = ["#0B6E4F", "#7AC943", "#C8553D", "#5BA8D6", "#E0B04A", "#7C6AA6", "#D98BA3"];

    // Neutral grey for "Everything else", never used for a single category
    public const string RestColor = "#9DB0A6";

    // True when the smallest categories were joined into an "Everything else" slice (always the last one)
    public bool HasRestSlice => Slices.Count < Report.ExpensesByCategory.Count;

    public string ColorOfSlice(int i) => SliceColor(i, HasRestSlice && i == Slices.Count - 1);

    // Slice i's colour, also used by the Dashboard's doughnut, so both charts colour the same way
    public static string SliceColor(int i, bool isRestSlice) => isRestSlice ? RestColor : SliceColors[i];

    // Table row i (biggest first): rows that went into "Everything else" get its grey
    public string ColorOfRow(int i) =>
        HasRestSlice && i >= Slices.Count - 1 ? RestColor : SliceColors[i];
}

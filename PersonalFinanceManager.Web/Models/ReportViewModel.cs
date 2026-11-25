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

    // The design's category colours, in this fixed order: biggest category first (D-81).
    // Checked with a colour-blindness validator: neighbours stay distinguishable for all three
    // kinds of colour blindness; the lighter ones are below 3:1 contrast on white, so every
    // number is also in the table next to the chart.
    public static readonly string[] SliceColors = ["#0B6E4F", "#7AC943", "#C8553D", "#5BA8D6", "#E0B04A", "#7C6AA6", "#D98BA3"];

    // Neutral grey for "Everything else", never used for a single category
    public const string RestColor = "#9DB0A6";

    // True when the smallest categories were joined into an "Everything else" slice (always the last one)
    public bool HasRestSlice => Slices.Count < Report.ExpensesByCategory.Count;

    public string ColorOfSlice(int i) =>
        HasRestSlice && i == Slices.Count - 1 ? RestColor : SliceColors[i];

    // Table row i (biggest first): rows that went into "Everything else" get its grey
    public string ColorOfRow(int i) =>
        HasRestSlice && i >= Slices.Count - 1 ? RestColor : SliceColors[i];
}

using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Web.Models;

// The Dashboard: the logged-in home page (D-87)
public class DashboardViewModel
{
    // This month, e.g. 1–30 November 2026, with its label "November 2026"
    public ReportPeriod Month { get; set; } = null!;

    // Total balance across all wallets (D-31)
    public decimal TotalBalance { get; set; }
    public int WalletCount { get; set; }

    // This month's numbers
    public CategoryReport Report { get; set; } = null!;
    public int IncomeCount { get; set; }

    // The expenses doughnut and its legend, coloured like the Reports page
    public List<CategoryShare> Slices { get; set; } = [];
    public bool HasRestSlice => Slices.Count < Report.ExpensesByCategory.Count;
    public string ColorOfSlice(int i) => ReportViewModel.SliceColor(i, HasRestSlice && i == Slices.Count - 1);

    public List<TransactionListItemViewModel> Latest { get; set; } = [];
}

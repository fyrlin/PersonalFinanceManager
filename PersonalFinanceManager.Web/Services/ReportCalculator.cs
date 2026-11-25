using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Services;

// One category's part of the expenses: "Food: 412.60 €, 22.5 %"
public record CategoryShare(string Name, string Icon, decimal Amount, decimal Percent);

// Totals for a set of transactions, and the expenses split by category
public record CategoryReport(decimal Income, decimal Expenses, List<CategoryShare> ExpensesByCategory)
{
    public decimal Net => Income - Expenses;
}

// The report's arithmetic, kept apart from the web page and the database so it can be unit-tested (D-80, D-100).
// Sums run here in C#, after the database has filtered the rows (D-50).
public static class ReportCalculator
{
    // A doughnut stays readable with a handful of slices, and the design has 7 colours: with more than 7
    // categories, the 6 biggest keep their own slice and the rest are joined into one, grey (D-81)
    public const int MaxSlices = 7;
    public const string RestLabel = "Everything else";

    // transactions: already filtered (user, period, wallet), each with its Category loaded
    public static CategoryReport Build(IReadOnlyCollection<Transaction> transactions)
    {
        var income = transactions.Where(t => t.Category.Type == TransactionType.Income).Sum(t => t.Amount);
        var expenses = transactions.Where(t => t.Category.Type == TransactionType.Expense).ToList();
        var expenseTotal = expenses.Sum(t => t.Amount);

        var byCategory = expenses
            .GroupBy(t => t.CategoryId)
            .Select(g => new CategoryShare(
                g.First().Category.Name,
                g.First().Category.Icon,
                g.Sum(t => t.Amount),
                Percent(g.Sum(t => t.Amount), expenseTotal)))
            .OrderByDescending(s => s.Amount)
            .ThenBy(s => s.Name)
            .ToList();

        return new CategoryReport(income, expenseTotal, byCategory);
    }

    // Share of the whole, rounded to 1 decimal; no expenses at all gives 0 %, not a division by zero (D-80)
    public static decimal Percent(decimal part, decimal whole) =>
        whole == 0 ? 0 : Math.Round(part / whole * 100, 1, MidpointRounding.AwayFromZero);

    // The doughnut's slices: every category, or with more than MaxSlices the biggest ones plus "Everything else".
    // The table next to the chart still lists every category.
    public static List<CategoryShare> ChartSlices(List<CategoryShare> rows)
    {
        if (rows.Count <= MaxSlices)
            return rows;

        var rest = rows.Skip(MaxSlices - 1).ToList();
        var restAmount = rest.Sum(r => r.Amount);
        var total = rows.Sum(r => r.Amount);

        return rows.Take(MaxSlices - 1)
            .Append(new CategoryShare(RestLabel, "tag", restAmount, Percent(restAmount, total)))
            .ToList();
    }
}

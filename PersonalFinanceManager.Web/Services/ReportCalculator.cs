using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Services;

// One category's part of the expenses: "Food: 412.60 €, 22.5 %"
public record CategoryShare(string Name, string Icon, decimal Amount, decimal Percent);

// Totals for a set of transactions, and the expenses split by category
public record CategoryReport(decimal Income, decimal Expenses, List<CategoryShare> ExpensesByCategory)
{
    public decimal Net => Income - Expenses;
}

// One month of the "Income vs. expenses" section; Month is the 1st of that month
public record MonthSummary(DateOnly Month, decimal Income, decimal Expenses)
{
    public decimal Net => Income - Expenses;
}

// Total balance at the end of a month, and how much it changed since the month before (null for the first)
public record MonthBalance(DateOnly Month, decimal Balance, decimal? Change);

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

    // The monthly sections show this many months (the design's "Last 6 months")
    public const int MonthCount = 6;

    // First of the MonthCount months shown: they end with the chosen period's last month,
    // but never go past the current month, so "This year" doesn't show empty future months
    public static DateOnly FirstMonth(DateOnly periodTo, DateOnly today)
    {
        var end = periodTo < today ? periodTo : today;
        return new DateOnly(end.Year, end.Month, 1).AddMonths(-(MonthCount - 1));
    }

    // Income and expenses of each of the MonthCount months from firstMonth. A quiet month in between gives 0,
    // but months before the first transaction ever are left out, like in BalanceByMonth (D-86).
    // transactions: every transaction up to the last month's end, so the first one can be found
    public static List<MonthSummary> Monthly(IReadOnlyCollection<Transaction> transactions, DateOnly firstMonth) =>
        Enumerable.Range(0, MonthCount)
            .Select(i => firstMonth.AddMonths(i))
            .Where(month => transactions.Any(t => t.Date < month.AddMonths(1)))
            .Select(month =>
            {
                var inMonth = transactions.Where(t => t.Date.Year == month.Year && t.Date.Month == month.Month).ToList();
                return new MonthSummary(
                    month,
                    inMonth.Where(t => t.Category.Type == TransactionType.Income).Sum(t => t.Amount),
                    inMonth.Where(t => t.Category.Type == TransactionType.Expense).Sum(t => t.Amount));
            })
            .ToList();

    // Total balance at the end of each month: the month before firstMonth (the starting point) and the
    // MonthCount months. Like a wallet's balance (D-31): starting balances + all income − all expenses up to that day.
    // Months before the first transaction are left out: wallets don't record when they were added, so
    // showing the starting balances in those months would suggest money that wasn't being tracked yet (D-86).
    // transactions: every transaction up to the last month's end, not only those in the shown months
    public static List<MonthBalance> BalanceByMonth(decimal startingBalance, IReadOnlyCollection<Transaction> transactions, DateOnly firstMonth)
    {
        var result = new List<MonthBalance>();
        if (transactions.Count == 0)
            return result;

        var firstTransaction = transactions.Min(t => t.Date);
        decimal? previous = null;

        for (var i = -1; i < MonthCount; i++)
        {
            var month = firstMonth.AddMonths(i);
            var monthEnd = month.AddMonths(1).AddDays(-1);
            if (monthEnd < firstTransaction)
                continue;

            var balance = startingBalance + transactions
                .Where(t => t.Date <= monthEnd)
                .Sum(t => t.Category.Type == TransactionType.Income ? t.Amount : -t.Amount);

            result.Add(new MonthBalance(month, balance, balance - previous));
            previous = balance;
        }

        return result;
    }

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

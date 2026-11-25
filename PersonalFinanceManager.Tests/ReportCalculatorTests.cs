using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Tests;

// Plain unit tests for the report arithmetic: no web app, no database (D-80, D-100)
public class ReportCalculatorTests
{
    private static int _nextId = 100;

    private static Category Cat(string name, TransactionType type) =>
        new() { Id = _nextId++, Name = name, Type = type, Icon = "tag" };

    private static Transaction Tx(Category category, decimal amount) =>
        new() { Category = category, CategoryId = category.Id, Amount = amount };

    [Fact]
    public void Totals_IncomeExpensesAndNet()
    {
        var salary = Cat("Salary", TransactionType.Income);
        var food = Cat("Food", TransactionType.Expense);

        var report = ReportCalculator.Build([Tx(salary, 2970m), Tx(food, 1000m), Tx(food, 837.05m)]);

        Assert.Equal(2970m, report.Income);
        Assert.Equal(1837.05m, report.Expenses);
        Assert.Equal(1132.95m, report.Net);
    }

    [Fact]
    public void ExpensesByCategory_AreGroupedSortedAndHavePercentages()
    {
        var rent = Cat("Rent", TransactionType.Expense);
        var food = Cat("Food", TransactionType.Expense);
        var salary = Cat("Salary", TransactionType.Income);

        var report = ReportCalculator.Build([Tx(food, 100m), Tx(rent, 600m), Tx(food, 300m), Tx(salary, 5000m)]);

        // Income isn't part of the expense breakdown; biggest category first
        Assert.Equal(["Rent", "Food"], report.ExpensesByCategory.Select(r => r.Name));
        Assert.Equal([600m, 400m], report.ExpensesByCategory.Select(r => r.Amount));
        Assert.Equal([60.0m, 40.0m], report.ExpensesByCategory.Select(r => r.Percent));
    }

    [Fact]
    public void Percentages_AreRoundedToOneDecimal()
    {
        Assert.Equal(33.3m, ReportCalculator.Percent(1m, 3m));
        Assert.Equal(66.7m, ReportCalculator.Percent(2m, 3m));
        Assert.Equal(0.1m, ReportCalculator.Percent(0.05m, 50m));   // 0.1 exactly: halves round up
    }

    [Fact]
    public void NoExpenses_GivesZeroPercent_NotAnError()
    {
        var report = ReportCalculator.Build([Tx(Cat("Salary", TransactionType.Income), 100m)]);

        Assert.Equal(0m, report.Expenses);
        Assert.Empty(report.ExpensesByCategory);
        Assert.Equal(0m, ReportCalculator.Percent(0m, 0m));
    }

    [Fact]
    public void NoTransactions_GivesAnEmptyReport()
    {
        var report = ReportCalculator.Build([]);

        Assert.Equal((0m, 0m, 0m), (report.Income, report.Expenses, report.Net));
    }

    [Fact]
    public void ChartSlices_UpTo7Categories_AreKeptAsTheyAre()
    {
        var rows = Enumerable.Range(1, 7).Select(i => new CategoryShare($"C{i}", "tag", 100 - i, 0)).ToList();

        Assert.Same(rows, ReportCalculator.ChartSlices(rows));
    }

    [Fact]
    public void ChartSlices_MoreThan7_JoinTheSmallestIntoEverythingElse()
    {
        // 9 categories of 10 € each, 90 € in total
        var rows = Enumerable.Range(1, 9).Select(i => new CategoryShare($"C{i}", "tag", 10m, 11.1m)).ToList();

        var slices = ReportCalculator.ChartSlices(rows);

        Assert.Equal(7, slices.Count);
        Assert.Equal(["C1", "C2", "C3", "C4", "C5", "C6"], slices.Take(6).Select(s => s.Name));
        Assert.Equal(ReportCalculator.RestLabel, slices[6].Name);
        Assert.Equal(30m, slices[6].Amount);     // C7 + C8 + C9
        Assert.Equal(33.3m, slices[6].Percent);
    }

    // ---------- Monthly sections (D-86) ----------

    private static Transaction TxOn(Category category, decimal amount, int year, int month, int day) =>
        new() { Category = category, CategoryId = category.Id, Amount = amount, Date = new DateOnly(year, month, day) };

    [Fact]
    public void FirstMonth_SixMonthsEndingWithThePeriod()
    {
        // October report: May–October
        Assert.Equal(new DateOnly(2026, 5, 1), ReportCalculator.FirstMonth(new DateOnly(2026, 10, 31), new DateOnly(2026, 11, 26)));
    }

    [Fact]
    public void FirstMonth_NeverGoesPastTheCurrentMonth()
    {
        // "This year" ends on 31 December, but on 26 November the last month shown is November: June–November
        Assert.Equal(new DateOnly(2026, 6, 1), ReportCalculator.FirstMonth(new DateOnly(2026, 12, 31), new DateOnly(2026, 11, 26)));
    }

    [Fact]
    public void FirstMonth_AcrossNewYear()
    {
        Assert.Equal(new DateOnly(2025, 9, 1), ReportCalculator.FirstMonth(new DateOnly(2026, 2, 28), new DateOnly(2026, 11, 26)));
    }

    [Fact]
    public void Monthly_SumsEachMonth_AndEmptyMonthsAreZero()
    {
        var salary = Cat("Salary", TransactionType.Income);
        var food = Cat("Food", TransactionType.Expense);

        var months = ReportCalculator.Monthly(
        [
            TxOn(salary, 2000m, 2026, 5, 15), TxOn(food, 300m, 2026, 5, 20), TxOn(food, 50m, 2026, 5, 31),
            TxOn(salary, 2100m, 2026, 10, 1),
            TxOn(food, 999m, 2026, 4, 30)   // before the window: not counted
        ], new DateOnly(2026, 5, 1));

        Assert.Equal(6, months.Count);
        Assert.Equal(new DateOnly(2026, 10, 1), months[5].Month);
        Assert.Equal((2000m, 350m, 1650m), (months[0].Income, months[0].Expenses, months[0].Net));
        Assert.Equal((0m, 0m), (months[2].Income, months[2].Expenses));   // July: nothing
        Assert.Equal(2100m, months[5].Income);
    }

    [Fact]
    public void BalanceByMonth_StartsTheMonthBefore_AndAddsUpEverythingSoFar()
    {
        var salary = Cat("Salary", TransactionType.Income);
        var food = Cat("Food", TransactionType.Expense);

        var balances = ReportCalculator.BalanceByMonth(1000m,
        [
            TxOn(salary, 500m, 2026, 1, 10),   // long before the window: still part of the balance
            TxOn(food, 200m, 2026, 4, 30),     // last day of the starting month
            TxOn(salary, 100m, 2026, 5, 1),
            TxOn(food, 50m, 2026, 7, 15)
        ], new DateOnly(2026, 5, 1));

        Assert.Equal(7, balances.Count);                       // April + May–October
        Assert.Equal(new DateOnly(2026, 4, 1), balances[0].Month);
        Assert.Equal(1300m, balances[0].Balance);              // 1000 + 500 − 200
        Assert.Null(balances[0].Change);
        Assert.Equal((1400m, 100m), (balances[1].Balance, balances[1].Change!.Value));   // May
        Assert.Equal((1400m, 0m), (balances[2].Balance, balances[2].Change!.Value));     // June: no change
        Assert.Equal((1350m, -50m), (balances[3].Balance, balances[3].Change!.Value));   // July
        Assert.Equal(1350m, balances[6].Balance);              // October
    }

    [Fact]
    public void BalanceByMonth_LeavesOutMonthsBeforeTheFirstTransaction()
    {
        var salary = Cat("Salary", TransactionType.Income);

        // First transaction in September: April–August didn't have any tracked money yet
        var balances = ReportCalculator.BalanceByMonth(1000m,
            [TxOn(salary, 500m, 2026, 9, 20), TxOn(salary, 100m, 2026, 10, 2)], new DateOnly(2026, 5, 1));

        Assert.Equal([new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1)], balances.Select(b => b.Month));
        Assert.Equal(1500m, balances[0].Balance);
        Assert.Null(balances[0].Change);   // the first shown month has nothing to compare with
        Assert.Equal((1600m, 100m), (balances[1].Balance, balances[1].Change!.Value));
    }

    [Fact]
    public void BalanceByMonth_WithoutTransactions_IsEmpty()
    {
        Assert.Empty(ReportCalculator.BalanceByMonth(1000m, [], new DateOnly(2026, 5, 1)));
    }

    [Fact]
    public void Monthly_LeavesOutMonthsBeforeTheFirstTransaction_ButKeepsQuietMonthsAfter()
    {
        var salary = Cat("Salary", TransactionType.Income);

        // First transaction in August; September has none; October has one
        var months = ReportCalculator.Monthly(
            [TxOn(salary, 100m, 2026, 8, 3), TxOn(salary, 200m, 2026, 10, 3)], new DateOnly(2026, 5, 1));

        Assert.Equal([new DateOnly(2026, 8, 1), new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1)], months.Select(m => m.Month));
        Assert.Equal(0m, months[1].Income);   // September stays, as a quiet month
    }
}

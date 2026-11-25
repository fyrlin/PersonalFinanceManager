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
}

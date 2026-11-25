using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Tests;

// Plain unit tests: no web app, no database (D-100)
public class BalanceCalculatorTests
{
    private static readonly Category Salary = new() { Name = "Salary", Type = TransactionType.Income };
    private static readonly Category Food = new() { Name = "Food", Type = TransactionType.Expense };

    private static Transaction Tx(Category category, decimal amount) =>
        new() { Category = category, Amount = amount };

    [Fact]
    public void NoTransactions_BalanceIsTheStartingAmount()
    {
        var wallet = new Wallet { InitialBalance = 100m };

        Assert.Equal(100m, BalanceCalculator.CurrentBalance(wallet));
    }

    [Fact]
    public void IncomeIsAdded_ExpensesAreSubtracted()
    {
        var wallet = new Wallet
        {
            InitialBalance = 100m,
            Transactions = { Tx(Salary, 50m), Tx(Food, 30m), Tx(Food, 0.10m) }
        };

        // 100 + 50 − 30 − 0.10
        Assert.Equal(119.90m, BalanceCalculator.CurrentBalance(wallet));
    }

    [Fact]
    public void NegativeStartingAmount_CanEndBelowZero()
    {
        var wallet = new Wallet
        {
            InitialBalance = -200m,
            Transactions = { Tx(Salary, 150m), Tx(Food, 75.50m) }
        };

        Assert.Equal(-125.50m, BalanceCalculator.CurrentBalance(wallet));
    }
}

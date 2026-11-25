using PersonalFinanceManager.Data;
namespace PersonalFinanceManager.Web.Services;

public static class BalanceCalculator
{
    public static decimal CurrentBalance(Wallet wallet)
    {
        var income = wallet.Transactions
            .Where(t=> t.Category.Type == TransactionType.Income)
            .Sum(t=>t.Amount);
        
        var expenses = wallet.Transactions
            .Where(t => t.Category.Type == TransactionType.Expense)
            .Sum(t => t.Amount);
        
        return wallet.InitialBalance + income - expenses;
        
    }
}
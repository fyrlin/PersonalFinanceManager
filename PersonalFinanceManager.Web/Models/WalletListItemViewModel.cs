using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// One wallet as shown on the Wallets page and the Delete page
public class WalletListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public WalletType Type { get; set; }
    public decimal Balance { get; set; }
    public int TransactionCount { get; set; }
}

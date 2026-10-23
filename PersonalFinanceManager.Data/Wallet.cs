using System.ComponentModel.DataAnnotations;

namespace PersonalFinanceManager.Data;

public class Wallet
{
    public int Id { get; set; }

    public string UserId { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;

    [MaxLength(100)]
    public string Name { get; set; } = null!;

    [MaxLength(500)]
    public string? Description { get; set; }

    public WalletType Type { get; set; }

    // Current balance is calculated from transactions, never stored (D-31)
    public decimal InitialBalance { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}

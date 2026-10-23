using System.ComponentModel.DataAnnotations;

namespace PersonalFinanceManager.Data;

public class Transaction
{
    public int Id { get; set; }

    public int WalletId { get; set; }
    public Wallet Wallet { get; set; } = null!;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    // Always positive; income or expense comes from the category (D-35, D-36)
    public decimal Amount { get; set; }

    public DateOnly Date { get; set; }

    [MaxLength(200)]
    public string? Description { get; set; }

    // UTC (D-39)
    public DateTime CreatedAt { get; set; }
}

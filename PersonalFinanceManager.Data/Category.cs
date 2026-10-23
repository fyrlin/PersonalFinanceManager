using System.ComponentModel.DataAnnotations;

namespace PersonalFinanceManager.Data;

public class Category
{
    public int Id { get; set; }

    [MaxLength(50)]
    public string Name { get; set; } = null!;

    [MaxLength(200)]
    public string? Description { get; set; }

    // Decides whether its transactions count as income or expense (D-35)
    public TransactionType Type { get; set; }

    // null = built-in category, visible to everyone (D-32)
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}

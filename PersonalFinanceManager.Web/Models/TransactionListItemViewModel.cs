using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// One transaction as shown in the list and on the Delete page
public class TransactionListItemViewModel
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string? Description { get; set; }
    public string CategoryName { get; set; } = null!;
    public string CategoryIcon { get; set; } = null!;
    public TransactionType Type { get; set; }
    public string WalletName { get; set; } = null!;
    public decimal Amount { get; set; }

    // The list shows the description, or the category name when there is none
    public string Title => string.IsNullOrWhiteSpace(Description) ? CategoryName : Description;

    // "+320.00 €" for income, "−54.80 €" (a real minus sign) for expenses (D-36)
    public string SignedAmount => (Type == TransactionType.Income ? "+" : "−") + Amount.ToString("N2") + " €";
}

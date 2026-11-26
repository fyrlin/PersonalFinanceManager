using System.Linq.Expressions;
using Microsoft.Extensions.Localization;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// One transaction as shown in the list, on the Delete page and on the Dashboard
public class TransactionListItemViewModel
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string? Description { get; set; }
    public string CategoryName { get; set; } = null!;
    public string CategoryIcon { get; set; } = null!;
    public bool CategoryIsBuiltIn { get; set; }   // built-in names are translated when shown (D-91)
    public TransactionType Type { get; set; }
    public string WalletName { get; set; } = null!;
    public decimal Amount { get; set; }

    // The category's name in the page's language (built-in ones are translated, D-91)
    public string CategoryNameIn(IStringLocalizer L) => L.CategoryName(CategoryName, CategoryIsBuiltIn);

    // The list shows the description, or the category name when there is none
    public string Title(IStringLocalizer L) => string.IsNullOrWhiteSpace(Description) ? CategoryNameIn(L) : Description;

    // "+320.00 €" for income, "−54.80 €" (a real minus sign) for expenses (D-36)
    public string SignedAmount => (Type == TransactionType.Income ? "+" : "−") + Amount.ToString("N2") + " €";

    // Used inside database queries (Transactions list, Delete page, Dashboard), so EF turns it into
    // SQL that reads only these columns
    public static readonly Expression<Func<Transaction, TransactionListItemViewModel>> FromTransaction = t =>
        new TransactionListItemViewModel
        {
            Id = t.Id,
            Date = t.Date,
            Description = t.Description,
            CategoryName = t.Category.Name,
            CategoryIcon = t.Category.Icon,
            CategoryIsBuiltIn = t.Category.UserId == null,
            Type = t.Category.Type,
            WalletName = t.Wallet.Name,
            Amount = t.Amount
        };
}

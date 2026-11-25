using Microsoft.AspNetCore.Mvc.Rendering;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// The Transactions page: the filters as they were sent, one page of results, and the dropdown options
public class TransactionIndexViewModel
{
    // Filters (from the query string, so a filtered view can be bookmarked, D-56)
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? WalletId { get; set; }
    public int? CategoryId { get; set; }
    public TransactionType? Type { get; set; }

    public List<TransactionListItemViewModel> Items { get; set; } = [];

    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int PageCount => Math.Max(1, (TotalCount + PageSize - 1) / PageSize);

    // False when the user has no transactions at all: the page then shows the "No transactions yet" state
    public bool HasAnyTransactions { get; set; }
    public bool IsFiltered => From != null || To != null || WalletId != null || CategoryId != null || Type != null;

    public List<SelectListItem> Wallets { get; set; } = [];
    public List<SelectListItem> Categories { get; set; } = [];
}

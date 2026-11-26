using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// One category as shown on the Categories page and the Delete page
public class CategoryListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public TransactionType Type { get; set; }
    public string Icon { get; set; } = null!;
    public bool IsBuiltIn { get; set; }
    public int TransactionCount { get; set; }
}

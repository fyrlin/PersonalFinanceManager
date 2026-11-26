using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PersonalFinanceManager.Web.Models;

// The fields the Add/Edit transaction form may send (D-51): no Id, no CreatedAt. Messages and names are
// English keys, translated through SharedResource (D-91).
// WalletId and CategoryId are checked for ownership in the controller (D-60).
public class TransactionFormViewModel
{
    // Nullable, so an empty box stays empty instead of showing 0
    [Required(ErrorMessage = "Enter an amount greater than 0.")]
    // The limits are written with a dot, so they must be read the same way in every language (D-91)
    [Range(typeof(decimal), "0.01", "1000000000", ErrorMessage = "Enter an amount greater than 0.", ParseLimitsInInvariantCulture = true)]
    [Display(Name = "Amount")]
    public decimal? Amount { get; set; }

    [Display(Name = "Date")]
    public DateOnly Date { get; set; }

    [Required(ErrorMessage = "Choose a wallet.")]
    [Display(Name = "Wallet")]
    public int? WalletId { get; set; }

    [Required(ErrorMessage = "Choose a category so this shows up in your reports.")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [StringLength(200, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    // Dropdown options, filled by the controller; never read from the form
    [BindNever, ValidateNever]
    public List<SelectListItem> Wallets { get; set; } = [];

    [BindNever, ValidateNever]
    public List<SelectListItem> Categories { get; set; } = [];
}

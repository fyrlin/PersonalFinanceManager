using System.ComponentModel.DataAnnotations;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// The messages and names are English keys, translated through SharedResource (D-91)
public class WalletFormViewModel
{
    [Required(ErrorMessage = "The {0} field is required.")]
    [StringLength(100, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Name")]
    public string Name { get; set; } = "";

    [Display(Name = "Type")]
    public WalletType Type { get; set; }

    [Display(Name = "Starting balance")]
    [Range(typeof(decimal), "-1000000000", "1000000000", ErrorMessage = "{0} must be between {1} and {2}.", ParseLimitsInInvariantCulture = true)]
    public decimal InitialBalance { get; set; }

    [StringLength(500, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Description")]
    public string? Description { get; set; }
}
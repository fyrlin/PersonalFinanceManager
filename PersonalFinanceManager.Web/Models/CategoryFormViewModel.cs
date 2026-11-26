using System.ComponentModel.DataAnnotations;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// The fields the New/Edit category form may send (D-51): no Id, no UserId
// The messages and names are English keys, translated through SharedResource (D-91)
public class CategoryFormViewModel
{
    [Required(ErrorMessage = "The {0} field is required.")]
    [StringLength(50, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Name")]
    public string Name { get; set; } = "";

    [Display(Name = "Type")]
    public TransactionType Type { get; set; }

    [Required(ErrorMessage = "Pick an icon.")]
    [Display(Name = "Icon")]
    public string Icon { get; set; } = "tag";

    [StringLength(200, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    // Not sent by the form: set by the controller when transactions use the category,
    // so the page shows the Type as fixed (D-35)
    public bool TypeLocked { get; set; }
}

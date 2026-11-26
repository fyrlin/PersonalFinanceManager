using System.ComponentModel.DataAnnotations;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// The fields the New/Edit category form may send (D-51): no Id, no UserId
public class CategoryFormViewModel
{
    [Required]
    [StringLength(50)]
    public string Name { get; set; } = "";

    public TransactionType Type { get; set; }

    [Required(ErrorMessage = "Pick an icon.")]
    public string Icon { get; set; } = "tag";

    [StringLength(200)]
    public string? Description { get; set; }

    // Not sent by the form: set by the controller when transactions use the category,
    // so the page shows the Type as fixed (D-35)
    public bool TypeLocked { get; set; }
}

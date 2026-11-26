using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace PersonalFinanceManager.Web.Models;

// The Profile form (D-89): the user's own details. Email is shown but never read from the form,
// because it is the login (changed through Identity's Manage pages instead)
public class ProfileFormViewModel
{
    [Required(ErrorMessage = "The {0} field is required.")]
    [StringLength(100, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [StringLength(100, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Workplace")]
    public string? WorkPlace { get; set; }

    [StringLength(100, ErrorMessage = "{0} can be at most {1} characters long.")]
    [Display(Name = "Preferred bank")]
    public string? PreferredBank { get; set; }

    [BindNever]
    public string Email { get; set; } = "";

    // The name as saved, for the page's header; the box below may hold an unsaved or invalid edit
    [BindNever]
    public string SavedName { get; set; } = "";

    // "MI" for Maria Ivanova: the circle in the navbar and on the Profile page
    public static string Initials(string? fullName) =>
        string.Concat((fullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));
}

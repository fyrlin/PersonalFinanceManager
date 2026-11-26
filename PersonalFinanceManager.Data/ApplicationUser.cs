using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace PersonalFinanceManager.Data;

public class ApplicationUser : IdentityUser
{
    // [PersonalData]: included in "Download your data" (D-90)
    [PersonalData]
    [MaxLength(100)]
    public string FullName { get; set; } = null!;
    
    [PersonalData]
    [MaxLength(100)]
    public string? WorkPlace {get; set;}
    
    [PersonalData]
    [MaxLength(100)]
    public string? PreferredBank {get; set;}
    
    [PersonalData]
    public DateTime CreatedAt { get; set; }
}
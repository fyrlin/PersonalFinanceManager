using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace PersonalFinanceManager.Data;

public class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public string FullName { get; set; } = null!;
    
    [MaxLength(100)]
    public string? WorkPlace {get; set;}
    
    [MaxLength(100)]
    public string? PreferredBank {get; set;}
    
    public DateTime CreatedAt { get; set; }
}
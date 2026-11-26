using System.ComponentModel.DataAnnotations;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

public class WalletFormViewModel
{
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = "";

    public WalletType Type { get; set; }

    [Display(Name = "Starting balance")]
    [Range(typeof(decimal), "-1000000000", "1000000000")]
    public decimal InitialBalance { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }
}
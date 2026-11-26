using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PersonalFinanceManager.Web.Areas.Identity.Pages.Account.Manage
{
    // /Identity/Account/Manage would show Identity's profile (username and phone number);
    // the app's Profile page replaces it (D-89, D-90)
    public class IndexModel : PageModel
    {
        public IActionResult OnGet() => RedirectToAction("Index", "Profile", new { area = "" });
    }
}

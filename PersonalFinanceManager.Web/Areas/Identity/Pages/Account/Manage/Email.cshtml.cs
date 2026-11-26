#nullable disable

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using PersonalFinanceManager.Data;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PersonalFinanceManager.Web.Areas.Identity.Pages.Account.Manage
{
    // Changing the email, which is also the login name (D-90).
    // Microsoft's version emails a confirmation link to the new address; the app has no email
    // service (D-95), so the change happens directly, after the current password is checked.
    public class EmailModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IStringLocalizer<SharedResource> _localizer;

        public EmailModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
            IStringLocalizer<SharedResource> localizer)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _localizer = localizer;
        }

        public string Email { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "The {0} field is required.")]
            [EmailAddress(ErrorMessage = "Enter a valid email address.")]
            [Display(Name = "New email")]
            public string NewEmail { get; set; }

            // Asked again, so someone at an unlocked computer can't take over the account
            [Required(ErrorMessage = "The {0} field is required.")]
            [DataType(DataType.Password)]
            [Display(Name = "Current password")]
            public string Password { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return NotFound();

            Email = user.Email;
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return NotFound();

            Email = user.Email;
            if (!ModelState.IsValid)
                return Page();

            if (!await _userManager.CheckPasswordAsync(user, Input.Password))
            {
                ModelState.AddModelError("Input.Password", _localizer["That password isn't right."]);
                return Page();
            }

            var newEmail = Input.NewEmail.Trim();
            if (string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = "Your email is unchanged.";
                return RedirectToPage();
            }

            // The email is also the login name; Identity refuses a name that another account already uses
            var nameResult = await _userManager.SetUserNameAsync(user, newEmail);
            if (!nameResult.Succeeded)
            {
                ModelState.AddModelError("Input.NewEmail", _localizer["Another account already uses this email."]);
                return Page();
            }
            await _userManager.SetEmailAsync(user, newEmail);

            // The login cookie still holds the old name: renew it
            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "Your email has been changed. Use the new one to log in.";
            return RedirectToPage();
        }
    }
}

#nullable disable

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using PersonalFinanceManager.Data;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Web.Areas.Identity.Pages.Account.Manage
{
    // Deleting the account with all its data (D-37, D-90). Microsoft's version only deletes the user,
    // which fails here: the user's transactions block deleting their wallets (DeleteBehavior.Restrict)
    public class DeletePersonalDataModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly UserDataService _userData;
        private readonly ILogger<DeletePersonalDataModel> _logger;

        public DeletePersonalDataModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
            UserDataService userData, IStringLocalizer<SharedResource> localizer, ILogger<DeletePersonalDataModel> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _localizer = localizer;
            _userData = userData;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "The {0} field is required.")]
            [DataType(DataType.Password)]
            [Display(Name = "Your password")]
            public string Password { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            return user == null ? NotFound() : Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return NotFound();

            if (!ModelState.IsValid)
                return Page();

            // The password is asked again, so a moment at an unlocked computer isn't enough to delete everything
            if (!await _userManager.CheckPasswordAsync(user, Input.Password))
            {
                ModelState.AddModelError("Input.Password", _localizer["That password isn't right."]);
                return Page();
            }

            var result = await _userData.DeleteAllAsync(user);
            if (!result.Succeeded)
                throw new InvalidOperationException("Unexpected error occurred deleting user.");

            await _signInManager.SignOutAsync();
            _logger.LogInformation("User with ID '{UserId}' deleted themselves.", user.Id);

            return Redirect("~/");
        }
    }
}

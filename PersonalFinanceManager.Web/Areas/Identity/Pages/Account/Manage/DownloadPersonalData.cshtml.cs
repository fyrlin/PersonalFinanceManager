#nullable disable

using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using PersonalFinanceManager.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Web.Areas.Identity.Pages.Account.Manage
{
    // "Download your data" (GDPR, D-90): the user's [PersonalData] fields plus their wallets,
    // own categories and transactions, as one JSON file
    public class DownloadPersonalDataModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly UserDataService _userData;
        private readonly ILogger<DownloadPersonalDataModel> _logger;

        public DownloadPersonalDataModel(UserManager<ApplicationUser> userManager, UserDataService userData,
            ILogger<DownloadPersonalDataModel> logger)
        {
            _userManager = userManager;
            _userData = userData;
            _logger = logger;
        }

        public IActionResult OnGet() => NotFound();

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return NotFound();

            _logger.LogInformation("User with ID '{UserId}' asked for their personal data.", user.Id);

            // Every property marked [PersonalData]: Identity's own (Id, UserName, Email…) and ours (FullName…)
            var profile = typeof(ApplicationUser).GetProperties()
                .Where(p => Attribute.IsDefined(p, typeof(PersonalDataAttribute)))
                .ToDictionary(p => p.Name, p => p.GetValue(user)?.ToString());

            var data = new { Profile = profile, Data = await _userData.ExportAsync(user.Id) };

            Response.Headers.TryAdd("Content-Disposition", "attachment; filename=PersonalData.json");
            return new FileContentResult(
                JsonSerializer.SerializeToUtf8Bytes(data, new JsonSerializerOptions { WriteIndented = true }),
                "application/json");
        }
    }
}

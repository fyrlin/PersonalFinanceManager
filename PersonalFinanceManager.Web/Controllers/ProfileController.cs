using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Models;

namespace PersonalFinanceManager.Web.Controllers;

// The logged-in user's own details (D-22, D-89). There is no ID in the address: it's always "me",
// read from the login cookie, so nobody can open someone else's profile
public class ProfileController(UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index()
    {
        var user = await userManager.GetUserAsync(User);
        if (user == null)
            return NotFound();

        return View(new ProfileFormViewModel
        {
            FullName = user.FullName,
            WorkPlace = user.WorkPlace,
            PreferredBank = user.PreferredBank,
            Email = user.Email ?? "",
            SavedName = user.FullName
        });
    }

    [HttpPost]
    public async Task<IActionResult> Index(ProfileFormViewModel form)
    {
        var user = await userManager.GetUserAsync(User);
        if (user == null)
            return NotFound();

        form.Email = user.Email ?? "";
        form.SavedName = user.FullName;
        if (!ModelState.IsValid)
            return View(form);

        user.FullName = form.FullName.Trim();
        user.WorkPlace = string.IsNullOrWhiteSpace(form.WorkPlace) ? null : form.WorkPlace.Trim();
        user.PreferredBank = string.IsNullOrWhiteSpace(form.PreferredBank) ? null : form.PreferredBank.Trim();

        // Through UserManager, not AppDbContext: Identity also updates its own bookkeeping (security stamp etc.)
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View(form);
        }

        TempData["Message"] = "Profile saved";
        return RedirectToAction(nameof(Index));
    }
}

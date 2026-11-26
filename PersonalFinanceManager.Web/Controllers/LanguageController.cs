using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace PersonalFinanceManager.Web.Controllers;

// The EN | BG switch in the navbar (D-91): remembers the choice in a cookie for a year
[AllowAnonymous]
public class LanguageController : Controller
{
    public static readonly string[] Supported = ["en", "bg"];

    [HttpPost]
    public IActionResult Set(string culture, string? returnUrl)
    {
        if (!Supported.Contains(culture))
            culture = Supported[0];

        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax });

        // Back to the same page; only addresses inside this site, so the switch can't send anyone elsewhere
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }
}

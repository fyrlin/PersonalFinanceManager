using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinanceManager.Web.Models;

namespace PersonalFinanceManager.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // Unexpected errors (exceptions) outside Development; Development shows the detailed error page instead
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [IgnoreAntiforgeryToken]   // the failed request may have been a form POST
    public IActionResult Error()
    {
        var model = StatusPageViewModel.For(500);
        model.RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

        Response.StatusCode = 500;
        return View("StatusPage", model);
    }

    // Page for an empty error response such as 404 Not Found: Program.cs re-runs the request
    // here (UseStatusCodePagesWithReExecute), and the browser keeps the original address (D-84)
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [IgnoreAntiforgeryToken]   // the failed request may have been a form POST
    public IActionResult HttpStatus(int code)
    {
        // Keep the real status code, so browsers and tests still see e.g. 404, not 200
        Response.StatusCode = code;
        return View("StatusPage", StatusPageViewModel.For(code));
    }
}

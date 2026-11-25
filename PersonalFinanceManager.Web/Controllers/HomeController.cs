using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Models;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Web.Controllers;

[AllowAnonymous]
public class HomeController(AppDbContext context, UserManager<ApplicationUser> userManager) : Controller
{
    // Visitors get the landing page; logged-in users get their Dashboard at the same address (D-56, D-87)
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated != true)
            return View();

        var userId = userManager.GetUserId(User);
        var month = ReportPeriod.Resolve(ReportPeriod.ThisMonth, null, null, DateOnly.FromDateTime(DateTime.Today));

        // Total balance: every wallet with its transactions, as on the Wallets page (D-31, D-60)
        var wallets = await context.Wallets
            .Where(w => w.UserId == userId)
            .Include(w => w.Transactions)
            .ThenInclude(t => t.Category)
            .ToListAsync();

        // This month's transactions, from the wallets already loaded: no second query
        var thisMonth = wallets
            .SelectMany(w => w.Transactions)
            .Where(t => t.Date >= month.From && t.Date <= month.To)
            .ToList();
        var report = ReportCalculator.Build(thisMonth);

        return View("Dashboard", new DashboardViewModel
        {
            Month = month,
            TotalBalance = wallets.Sum(BalanceCalculator.CurrentBalance),
            WalletCount = wallets.Count,
            Report = report,
            IncomeCount = thisMonth.Count(t => t.Category.Type == TransactionType.Income),
            Slices = ReportCalculator.ChartSlices(report.ExpensesByCategory),
            Latest = await context.Transactions
                .Where(t => t.Wallet.UserId == userId)
                .OrderByDescending(t => t.Date)
                .ThenByDescending(t => t.Id)
                .Take(5)
                .Select(TransactionListItemViewModel.FromTransaction)
                .ToListAsync()
        });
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

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Models;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Web.Controllers;

public class ReportsController(AppDbContext context, UserManager<ApplicationUser> userManager) : Controller
{
    // GET /Reports?period=lastMonth&walletId=2
    // GET /Reports?period=custom&from=2026-10-01&to=2026-10-15
    public async Task<IActionResult> Index(string? period, DateOnly? from, DateOnly? to, int? walletId)
    {
        var userId = userManager.GetUserId(User);
        var range = ReportPeriod.Resolve(period, from, to, DateOnly.FromDateTime(DateTime.Today));

        // Filter in the database (only this user's wallets, the period, maybe one wallet),
        // then add up in C# (D-50, D-60)
        var query = context.Transactions
            .Where(t => t.Wallet.UserId == userId && t.Date >= range.From && t.Date <= range.To);
        if (walletId != null)
            query = query.Where(t => t.WalletId == walletId);

        var transactions = await query.Include(t => t.Category).ToListAsync();
        var report = ReportCalculator.Build(transactions);

        return View(new ReportViewModel
        {
            Period = range,
            WalletId = walletId,
            Wallets = await context.Wallets
                .Where(w => w.UserId == userId)
                .OrderBy(w => w.Name)
                .Select(w => new SelectListItem(w.Name, w.Id.ToString(), w.Id == walletId))
                .ToListAsync(),
            Report = report,
            Slices = ReportCalculator.ChartSlices(report.ExpensesByCategory)
        });
    }
}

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
        var today = DateOnly.FromDateTime(DateTime.Today);
        var range = ReportPeriod.Resolve(period, from, to, today);

        // The 6 months of the monthly sections (D-86)
        var firstMonth = ReportCalculator.FirstMonth(range.To, today);
        var lastMonthEnd = firstMonth.AddMonths(ReportCalculator.MonthCount).AddDays(-1);

        // One database query for all three sections: the user's transactions (D-60) up to the last day
        // any section needs, maybe for one wallet. The balance needs everything before that day too.
        var lastDay = range.To > lastMonthEnd ? range.To : lastMonthEnd;
        var query = context.Transactions.Where(t => t.Wallet.UserId == userId && t.Date <= lastDay);
        if (walletId != null)
            query = query.Where(t => t.WalletId == walletId);
        var transactions = await query.Include(t => t.Category).ToListAsync();

        // The rest happens in C# (D-50)
        var inPeriod = transactions.Where(t => t.Date >= range.From && t.Date <= range.To).ToList();
        var report = ReportCalculator.Build(inPeriod);

        var wallets = await context.Wallets
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.Name)
            .ToListAsync();

        // The monthly sections cover the chosen wallet, or all of them, from the day tracking began (D-88)
        var shownWallets = wallets.Where(w => walletId == null || w.Id == walletId).ToList();
        var trackingStart = ReportCalculator.TrackingStart(shownWallets, transactions);

        return View(new ReportViewModel
        {
            Period = range,
            WalletId = walletId,
            Wallets = wallets.Select(w => new SelectListItem(w.Name, w.Id.ToString(), w.Id == walletId)).ToList(),
            Report = report,
            Slices = ReportCalculator.ChartSlices(report.ExpensesByCategory),
            FirstMonth = firstMonth,
            Months = ReportCalculator.Monthly(transactions, firstMonth, trackingStart),
            Balances = ReportCalculator.BalanceByMonth(shownWallets, transactions, firstMonth)
        });
    }
}

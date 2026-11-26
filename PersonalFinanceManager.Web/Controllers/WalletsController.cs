using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Models;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Web.Controllers;

public class WalletsController(AppDbContext context, UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = userManager.GetUserId(User);

        // Only the logged-in user's wallets (D-60), with their transactions
        // and each transaction's category, needed for the balance
        var wallets = await context.Wallets
            .Where(w => w.UserId == userId)
            .Include(w => w.Transactions)
            .ThenInclude(t => t.Category)
            .OrderBy(w => w.Name)
            .ToListAsync();

        // Totals are calculated in C#, not in the database (D-50)
        var model = wallets.Select(ToListItem).ToList();

        return View(model);
    }

    // GET /Wallets/Create: show the empty form
    public IActionResult Create()
    {
        return View(new WalletFormViewModel());
    }

    // POST /Wallets/Create: receive the filled-in form
    [HttpPost]
    public async Task<IActionResult> Create(WalletFormViewModel form)
    {
        // Something wrong (e.g. no name): show the form again, with the messages
        if (!ModelState.IsValid)
            return View(form);

        context.Wallets.Add(new Wallet
        {
            UserId = userManager.GetUserId(User)!,   // owner is set here, never from the form (D-51)
            Name = form.Name,
            Type = form.Type,
            InitialBalance = form.InitialBalance,
            Description = form.Description,
            CreatedAt = DateTime.UtcNow   // D-39, D-88
        });
        await context.SaveChangesAsync();

        // Redirect, so refreshing the page doesn't create the wallet twice (D-53)
        TempData["Message"] = "Wallet created";
        return RedirectToAction(nameof(Index));
    }

    // GET /Wallets/Edit/5: the form, filled with the wallet's current values
    public async Task<IActionResult> Edit(int id)
    {
        var wallet = await FindOwnWalletAsync(id);
        if (wallet == null)
            return NotFound();

        return View(new WalletFormViewModel
        {
            Name = wallet.Name,
            Type = wallet.Type,
            InitialBalance = wallet.InitialBalance,
            Description = wallet.Description
        });
    }

    // POST /Wallets/Edit/5
    [HttpPost]
    public async Task<IActionResult> Edit(int id, WalletFormViewModel form)
    {
        // Ownership first: someone else's wallet is "not found", even with an invalid form (D-60)
        var wallet = await FindOwnWalletAsync(id);
        if (wallet == null)
            return NotFound();

        if (!ModelState.IsValid)
            return View(form);

        wallet.Name = form.Name;
        wallet.Type = form.Type;
        wallet.InitialBalance = form.InitialBalance;
        wallet.Description = form.Description;
        await context.SaveChangesAsync();

        TempData["Message"] = "Wallet saved";
        return RedirectToAction(nameof(Index));
    }

    // GET /Wallets/Delete/5: "Are you sure?" page; never deletes anything (D-54)
    public async Task<IActionResult> Delete(int id)
    {
        var userId = userManager.GetUserId(User);

        var wallet = await context.Wallets
            .Where(w => w.Id == id && w.UserId == userId)
            .Include(w => w.Transactions)
            .ThenInclude(t => t.Category)
            .FirstOrDefaultAsync();
        if (wallet == null)
            return NotFound();

        // The page shows "can't delete" instead of the button while transactions exist (D-37)
        return View(ToListItem(wallet));
    }

    // POST /Wallets/Delete/5: actually deletes
    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var wallet = await FindOwnWalletAsync(id);
        if (wallet == null)
            return NotFound();

        // A wallet with transactions can't be deleted (D-37); the database would refuse too
        if (await context.Transactions.AnyAsync(t => t.WalletId == id))
            return RedirectToAction(nameof(Delete), new { id });

        context.Wallets.Remove(wallet);
        await context.SaveChangesAsync();

        TempData["Message"] = "Wallet deleted";
        return RedirectToAction(nameof(Index));
    }

    // The wallet with this ID, but only if it belongs to the logged-in user; otherwise null (D-60)
    private Task<Wallet?> FindOwnWalletAsync(int id)
    {
        var userId = userManager.GetUserId(User);
        return context.Wallets.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId);
    }

    // Needs wallet.Transactions loaded, each with its Category
    private static WalletListItemViewModel ToListItem(Wallet wallet) => new()
    {
        Id = wallet.Id,
        Name = wallet.Name,
        Type = wallet.Type,
        Balance = BalanceCalculator.CurrentBalance(wallet),
        TransactionCount = wallet.Transactions.Count
    };
}

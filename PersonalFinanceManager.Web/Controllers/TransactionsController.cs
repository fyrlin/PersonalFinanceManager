using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Models;

namespace PersonalFinanceManager.Web.Controllers;

public class TransactionsController(AppDbContext context, UserManager<ApplicationUser> userManager) : Controller
{
    public const int PageSize = 20;

    // GET /Transactions?from=2026-10-01&to=2026-10-31&walletId=2&categoryId=5&type=Expense&page=2
    // Every filter is optional; together they narrow the list down (D-56)
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, int? walletId, int? categoryId,
        TransactionType? type, int page = 1)
    {
        var userId = userManager.GetUserId(User);

        // A transaction belongs to the user who owns its wallet (D-60)
        var mine = context.Transactions.Where(t => t.Wallet.UserId == userId);

        var query = mine;
        if (from != null)
            query = query.Where(t => t.Date >= from);
        if (to != null)
            query = query.Where(t => t.Date <= to);   // both ends included (D-41)
        if (walletId != null)
            query = query.Where(t => t.WalletId == walletId);
        if (categoryId != null)
            query = query.Where(t => t.CategoryId == categoryId);
        if (type != null)
            query = query.Where(t => t.Category.Type == type);   // the type comes from the category (D-35)

        var totalCount = await query.CountAsync();
        var pageCount = Math.Max(1, (totalCount + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 1, pageCount);

        var model = new TransactionIndexViewModel
        {
            From = from,
            To = to,
            WalletId = walletId,
            CategoryId = categoryId,
            Type = type,
            Items = await query
                .OrderByDescending(t => t.Date)
                .ThenByDescending(t => t.Id)   // same day: the one added last comes first
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(ToListItem)
                .ToListAsync(),
            Page = page,
            PageSize = PageSize,
            TotalCount = totalCount,
            HasAnyTransactions = totalCount > 0 || await mine.AnyAsync(),
            Wallets = await WalletOptionsAsync(userId, walletId),
            Categories = await CategoryOptionsAsync(userId, categoryId)
        };

        return View(model);
    }

    // GET /Transactions/Create?walletId=2: a wallet's "Add" link can preselect it
    public async Task<IActionResult> Create(int? walletId)
    {
        var userId = userManager.GetUserId(User);
        var wallets = await WalletOptionsAsync(userId, null);

        // The asked-for wallet if it's one of the user's, otherwise the first one (null when there are none)
        var preselected = wallets.FirstOrDefault(w => w.Value == walletId?.ToString()) ?? wallets.FirstOrDefault();

        var form = new TransactionFormViewModel
        {
            Date = DateOnly.FromDateTime(DateTime.Today),
            WalletId = preselected == null ? null : int.Parse(preselected.Value),
            Wallets = wallets,
            Categories = await CategoryOptionsAsync(userId, null)
        };

        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Create(TransactionFormViewModel form)
    {
        await ValidateAsync(form);
        if (!ModelState.IsValid)
        {
            await FillOptionsAsync(form);
            return View(form);
        }

        context.Transactions.Add(new Transaction
        {
            WalletId = form.WalletId!.Value,
            CategoryId = form.CategoryId!.Value,
            Amount = form.Amount!.Value,
            Date = form.Date,
            Description = form.Description,
            CreatedAt = DateTime.UtcNow   // D-39
        });
        await context.SaveChangesAsync();

        TempData["Message"] = "Transaction saved";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var transaction = await FindOwnTransactionAsync(id);
        if (transaction == null)
            return NotFound();

        var form = new TransactionFormViewModel
        {
            Amount = transaction.Amount,
            Date = transaction.Date,
            WalletId = transaction.WalletId,
            CategoryId = transaction.CategoryId,
            Description = transaction.Description
        };
        await FillOptionsAsync(form);

        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, TransactionFormViewModel form)
    {
        var transaction = await FindOwnTransactionAsync(id);
        if (transaction == null)
            return NotFound();

        await ValidateAsync(form);
        if (!ModelState.IsValid)
        {
            await FillOptionsAsync(form);
            return View(form);
        }

        transaction.WalletId = form.WalletId!.Value;
        transaction.CategoryId = form.CategoryId!.Value;
        transaction.Amount = form.Amount!.Value;
        transaction.Date = form.Date;
        transaction.Description = form.Description;
        await context.SaveChangesAsync();

        TempData["Message"] = "Transaction saved";
        return RedirectToAction(nameof(Index));
    }

    // GET /Transactions/Delete/5: "Are you sure?" page (D-54)
    public async Task<IActionResult> Delete(int id)
    {
        var userId = userManager.GetUserId(User);
        var item = await context.Transactions
            .Where(t => t.Id == id && t.Wallet.UserId == userId)
            .Select(ToListItem)
            .FirstOrDefaultAsync();
        if (item == null)
            return NotFound();

        return View(item);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var transaction = await FindOwnTransactionAsync(id);
        if (transaction == null)
            return NotFound();

        context.Transactions.Remove(transaction);
        await context.SaveChangesAsync();

        TempData["Message"] = "Transaction deleted";
        return RedirectToAction(nameof(Index));
    }

    // The transaction with this ID, but only if it's in one of the user's wallets; otherwise null (D-60)
    private Task<Transaction?> FindOwnTransactionAsync(int id)
    {
        var userId = userManager.GetUserId(User);
        return context.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.Wallet.UserId == userId);
    }

    // Rules the attributes can't express (D-52)
    private async Task ValidateAsync(TransactionFormViewModel form)
    {
        var userId = userManager.GetUserId(User);

        if (form.Amount is decimal amount && decimal.Round(amount, 2) != amount)
            ModelState.AddModelError(nameof(form.Amount), "Use at most 2 decimal places.");

        // The submitted IDs could be anyone's: a hand-made form could file the transaction
        // into another user's wallet or category (D-60)
        if (form.WalletId != null &&
            !await context.Wallets.AnyAsync(w => w.Id == form.WalletId && w.UserId == userId))
            ModelState.AddModelError(nameof(form.WalletId), "Choose one of your wallets.");

        if (form.CategoryId != null &&
            !await context.Categories.AnyAsync(c => c.Id == form.CategoryId && (c.UserId == null || c.UserId == userId)))
            ModelState.AddModelError(nameof(form.CategoryId), "Choose one of your categories.");
    }

    private async Task FillOptionsAsync(TransactionFormViewModel form)
    {
        var userId = userManager.GetUserId(User);
        form.Wallets = await WalletOptionsAsync(userId, form.WalletId);
        form.Categories = await CategoryOptionsAsync(userId, form.CategoryId);
    }

    private async Task<List<SelectListItem>> WalletOptionsAsync(string? userId, int? selectedId) =>
        await context.Wallets
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.Name)
            .Select(w => new SelectListItem(w.Name, w.Id.ToString(), w.Id == selectedId))
            .ToListAsync();

    // Built-in + own categories, in an Income and an Expense group (<optgroup>, D-35)
    private async Task<List<SelectListItem>> CategoryOptionsAsync(string? userId, int? selectedId)
    {
        var categories = await context.Categories
            .Where(c => c.UserId == null || c.UserId == userId)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.Type })
            .ToListAsync();

        var groups = new Dictionary<TransactionType, SelectListGroup>
        {
            [TransactionType.Income] = new() { Name = "Income" },
            [TransactionType.Expense] = new() { Name = "Expense" }
        };

        return categories
            .OrderBy(c => c.Type)   // Income first
            .Select(c => new SelectListItem(c.Name, c.Id.ToString(), c.Id == selectedId) { Group = groups[c.Type] })
            .ToList();
    }

    // Used inside database queries, so EF turns it into SQL that reads only these columns
    private static readonly Expression<Func<Transaction, TransactionListItemViewModel>> ToListItem = t =>
        new TransactionListItemViewModel
        {
            Id = t.Id,
            Date = t.Date,
            Description = t.Description,
            CategoryName = t.Category.Name,
            CategoryIcon = t.Category.Icon,
            Type = t.Category.Type,
            WalletName = t.Wallet.Name,
            Amount = t.Amount
        };
}

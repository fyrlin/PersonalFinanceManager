using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Services;

// Everything about one user's own data as a whole: deleting the account, downloading the data (D-37, D-90)
public class UserDataService(AppDbContext context, UserManager<ApplicationUser> userManager)
{
    // Deletes the user and all their data, in a fixed order, inside one database transaction (D-37):
    // transactions first (they block deleting their wallets and categories), then wallets,
    // then the user's own categories, then the user. If any step fails, nothing is deleted.
    public async Task<IdentityResult> DeleteAllAsync(ApplicationUser user)
    {
        await using var dbTransaction = await context.Database.BeginTransactionAsync();

        await context.Transactions.Where(t => t.Wallet.UserId == user.Id).ExecuteDeleteAsync();
        await context.Wallets.Where(w => w.UserId == user.Id).ExecuteDeleteAsync();
        await context.Categories.Where(c => c.UserId == user.Id).ExecuteDeleteAsync();

        // UserManager uses the same AppDbContext (one per request), so this runs in the same transaction
        var result = await userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            await dbTransaction.RollbackAsync();
            return result;
        }

        await dbTransaction.CommitAsync();
        return result;
    }

    // The user's wallets, own categories and transactions, for the "Download your data" file (GDPR)
    public async Task<object> ExportAsync(string userId) => new
    {
        Wallets = await context.Wallets
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.Name)
            .Select(w => new { w.Name, Type = w.Type.ToString(), w.InitialBalance, w.Description, w.CreatedAt })
            .ToListAsync(),
        Categories = await context.Categories
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Name, Type = c.Type.ToString(), c.Icon, c.Description })
            .ToListAsync(),
        Transactions = await context.Transactions
            .Where(t => t.Wallet.UserId == userId)
            .OrderBy(t => t.Date).ThenBy(t => t.Id)
            .Select(t => new
            {
                t.Date,
                t.Amount,
                Type = t.Category.Type.ToString(),
                Category = t.Category.Name,
                Wallet = t.Wallet.Name,
                t.Description,
                t.CreatedAt
            })
            .ToListAsync()
    };
}

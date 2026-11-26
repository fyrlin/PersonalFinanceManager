using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Models;

namespace PersonalFinanceManager.Web.Controllers;

public class CategoriesController(AppDbContext context, UserManager<ApplicationUser> userManager,
    IStringLocalizer<SharedResource> L) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = userManager.GetUserId(User);

        // Built-in categories (no owner) + the user's own ones, never anyone else's (D-32, D-60)
        var categories = await context.Categories
            .Where(c => c.UserId == null || c.UserId == userId)
            .Select(c => new CategoryListItemViewModel
            {
                Id = c.Id,
                Name = c.Name,
                Type = c.Type,
                Icon = c.Icon,
                IsBuiltIn = c.UserId == null
            })
            .ToListAsync();

        // Built-ins first, like the design; then alphabetically by the name as shown, which for
        // built-ins depends on the language (D-91), so the sorting happens here and not in SQL
        var model = categories
            .OrderBy(c => c.IsBuiltIn ? 0 : 1)
            .ThenBy(c => L.CategoryName(c.Name, c.IsBuiltIn), StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return View(model);
    }

    // GET /Categories/Create?type=Income: "New category" in the Income section preselects Income
    public IActionResult Create(TransactionType? type)
    {
        return View(new CategoryFormViewModel { Type = type ?? TransactionType.Expense });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CategoryFormViewModel form)
    {
        await ValidateAsync(form, exceptId: null);
        if (!ModelState.IsValid)
            return View(form);

        context.Categories.Add(new Category
        {
            UserId = userManager.GetUserId(User),   // owner from the login cookie, never from the form (D-51)
            Name = form.Name,
            Type = form.Type,
            Icon = form.Icon,
            Description = form.Description
        });
        await context.SaveChangesAsync();

        TempData["Message"] = "Category created";
        return RedirectToAction(nameof(Index));
    }

    // Built-in categories have no owner, so they are "not found" here: they can't be edited (D-32)
    public async Task<IActionResult> Edit(int id)
    {
        var category = await FindOwnCategoryAsync(id);
        if (category == null)
            return NotFound();

        return View(new CategoryFormViewModel
        {
            Name = category.Name,
            Type = category.Type,
            Icon = category.Icon,
            Description = category.Description,
            TypeLocked = await IsInUseAsync(id)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, CategoryFormViewModel form)
    {
        var category = await FindOwnCategoryAsync(id);
        if (category == null)
            return NotFound();

        // Changing the type would turn all its transactions from income into expense or back (D-35)
        form.TypeLocked = await IsInUseAsync(id);
        if (form.TypeLocked && form.Type != category.Type)
            ModelState.AddModelError(nameof(form.Type), L["The type can't be changed while transactions use this category."]);

        await ValidateAsync(form, exceptId: id);
        if (!ModelState.IsValid)
            return View(form);

        category.Name = form.Name;
        category.Type = form.Type;
        category.Icon = form.Icon;
        category.Description = form.Description;
        await context.SaveChangesAsync();

        TempData["Message"] = "Category saved";
        return RedirectToAction(nameof(Index));
    }

    // GET /Categories/Delete/5: "Are you sure?" page (D-54)
    public async Task<IActionResult> Delete(int id)
    {
        var category = await FindOwnCategoryAsync(id);
        if (category == null)
            return NotFound();

        return View(new CategoryListItemViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Type = category.Type,
            Icon = category.Icon,
            TransactionCount = await context.Transactions.CountAsync(t => t.CategoryId == id)
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var category = await FindOwnCategoryAsync(id);
        if (category == null)
            return NotFound();

        // A category in use can't be deleted (D-37); the database would refuse too
        if (await IsInUseAsync(id))
            return RedirectToAction(nameof(Delete), new { id });

        context.Categories.Remove(category);
        await context.SaveChangesAsync();

        TempData["Message"] = "Category deleted";
        return RedirectToAction(nameof(Index));
    }

    // The user's own category with this ID; null for built-ins, other users' categories and unknown IDs (D-60)
    private Task<Category?> FindOwnCategoryAsync(int id)
    {
        var userId = userManager.GetUserId(User);
        return context.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
    }

    private Task<bool> IsInUseAsync(int categoryId) =>
        context.Transactions.AnyAsync(t => t.CategoryId == categoryId);

    // Rules the attributes can't express (D-52): a known icon, and no second category
    // with the same name and type among the built-ins and the user's own (D-32)
    private async Task ValidateAsync(CategoryFormViewModel form, int? exceptId)
    {
        form.Name = form.Name.Trim();

        if (!CategoryIcons.All.Contains(form.Icon))
            ModelState.AddModelError(nameof(form.Icon), L["Pick an icon from the list."]);

        var userId = userManager.GetUserId(User);
        var sameType = await context.Categories
            .Where(c => (c.UserId == null || c.UserId == userId) && c.Type == form.Type && c.Id != exceptId)
            .Select(c => new { c.Name, IsBuiltIn = c.UserId == null })
            .ToListAsync();

        // A built-in counts under its stored English name and under the name the user sees
        // (in Bulgarian, "Храна" clashes with the built-in Food, D-91)
        var takenNames = sameType.Select(c => c.Name).Concat(sameType.Where(c => c.IsBuiltIn).Select(c => L[c.Name].Value));

        // Compared in C#, ignoring upper/lower case: "food" clashes with "Food", "храна" with "Храна"
        // (SQLite's own case-insensitive comparison only knows Latin letters)
        if (takenNames.Any(n => string.Equals(n, form.Name, StringComparison.CurrentCultureIgnoreCase)))
            ModelState.AddModelError(nameof(form.Name), form.Type == TransactionType.Income
                ? L["There is already an income category called \"{0}\".", form.Name]
                : L["There is already an expense category called \"{0}\".", form.Name]);
    }
}

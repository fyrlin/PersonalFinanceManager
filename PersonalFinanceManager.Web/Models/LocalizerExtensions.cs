using Microsoft.Extensions.Localization;

namespace PersonalFinanceManager.Web.Models;

// Small translation helpers used across views and controllers (D-91)
public static class LocalizerExtensions
{
    // Built-in categories are stored in English and shown in the page's language; the user's own
    // categories (and "Everything else", marked built-in for this) are shown as typed
    public static string CategoryName(this IStringLocalizer L, string name, bool isBuiltIn) =>
        isBuiltIn ? L[name] : name;

    // "1 wallet" / "3 wallets": the two forms are separate texts, so each language can word them
    public static string Count(this IStringLocalizer L, int n, string one, string many) =>
        L[n == 1 ? one : many, n];

    // Enum values (Cash, Bank, Income, Expense…) shown in the page's language
    public static string Enum<T>(this IStringLocalizer L, T value) where T : struct, System.Enum =>
        L[value.ToString()];

    // Options for a dropdown of an enum (wallet type, income/expense), in the page's language
    public static List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> EnumOptions<T>(this IStringLocalizer L)
        where T : struct, System.Enum =>
        System.Enum.GetValues<T>()
            .Select(v => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(L[v.ToString()], Convert.ToInt32(v).ToString()))
            .ToList();
}

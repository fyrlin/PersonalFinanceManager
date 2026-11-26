using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Services;

// Fills a Development database with a demo user and about seven months of realistic data, so the
// reports, charts and Dashboard have something to show when presenting (D-47).
// Runs at startup in Development when "DemoData:Enabled" is true; does nothing if the demo user exists.
public static class DemoDataSeeder
{
    public const string Email = "demo@example.com";
    public const string Password = "Demo-pass-123";

    // Built-in category IDs (D-33)
    private const int Salary = 1, Freelance = 2, Gifts = 3, Food = 5, Rent = 6, Utilities = 7,
        Transport = 8, Health = 9, Entertainment = 10, Shopping = 11;

    public static async Task SeedAsync(IServiceProvider services)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(Email) != null)
            return;

        var context = services.GetRequiredService<AppDbContext>();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-6);
        var started = firstMonth.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc);

        // The user, through UserManager so the password is hashed like any other (D-47)
        var user = new ApplicationUser
        {
            UserName = Email,
            Email = Email,
            EmailConfirmed = true,
            FullName = "Maria Ivanova",
            WorkPlace = "Sofia Tech Ltd",
            PreferredBank = "UniCredit Bulbank",
            CreatedAt = started
        };
        var result = await users.CreateAsync(user, Password);
        if (!result.Succeeded)
            throw new InvalidOperationException("Demo user could not be created: " + string.Join(" ", result.Errors.Select(e => e.Description)));

        Wallet NewWallet(string name, WalletType type, decimal initialBalance, string? description = null) => new()
        {
            UserId = user.Id, Name = name, Type = type, InitialBalance = initialBalance,
            Description = description, CreatedAt = started
        };
        var cash = NewWallet("Cash", WalletType.Cash, 240m);
        var bank = NewWallet("Bank", WalletType.Bank, 1860.50m, "Salary account");
        var savings = NewWallet("Savings", WalletType.Savings, 6200m, "Emergency fund");
        var card = NewWallet("Card", WalletType.Card, 0m, "Debit card");
        context.Wallets.AddRange(cash, bank, savings, card);

        // Two custom categories, so the Categories page shows the user's own next to the built-ins
        var interest = new Category { UserId = user.Id, Name = "Interest", Type = TransactionType.Income, Icon = "chart" };
        var subscriptions = new Category { UserId = user.Id, Name = "Subscriptions", Type = TransactionType.Expense, Icon = "receipt" };
        context.Categories.AddRange(interest, subscriptions);
        await context.SaveChangesAsync();

        // Transactions: the same every time (fixed random seed), and never in the future
        var random = new Random(42);
        var rows = new List<Transaction>();
        void Add(Wallet wallet, int categoryId, decimal amount, DateOnly date, string description)
        {
            if (date <= today)
                rows.Add(new Transaction
                {
                    WalletId = wallet.Id, CategoryId = categoryId, Amount = amount, Date = date,
                    Description = description, CreatedAt = date.ToDateTime(new TimeOnly(18, 0), DateTimeKind.Utc)
                });
        }
        decimal Between(int min, int max) => Math.Round(min + (decimal)random.NextDouble() * (max - min), 2);
        DateOnly Day(DateOnly month, int day) => month.AddDays(Math.Min(day, month.AddMonths(1).AddDays(-1).Day) - 1);

        for (var m = 0; m <= 6; m++)
        {
            var month = firstMonth.AddMonths(m);
            var name = month.ToString("MMMM");

            // Income
            Add(bank, Salary, 2650m, Day(month, 15), $"{name} salary");
            if (m % 2 == 1)
                Add(bank, Freelance, Between(250, 600), Day(month, 20), $"Freelance invoice #{110 + m}");
            Add(savings, interest.Id, Math.Round(6200m * 0.002m + m, 2), Day(month, 28), "Savings interest");
            if (m == 3)
                Add(cash, Gifts, 150m, Day(month, 9), "Birthday gift");

            // Fixed costs
            Add(bank, Rent, 780m, Day(month, 1), "Rent");
            Add(bank, Utilities, Between(55, 95), Day(month, 8), "Electricity bill");
            Add(bank, Utilities, 35.80m, Day(month, 10), "Internet and phone");
            Add(card, subscriptions.Id, 12.99m, Day(month, 3), "Music streaming");
            Add(card, subscriptions.Id, 9.99m, Day(month, 12), "Video streaming");
            Add(cash, Transport, 32m, Day(month, 2), "Monthly transport pass");

            // Everyday spending
            foreach (var day in new[] { 4, 11, 18, 25 })
                Add(card, Food, Between(38, 92), Day(month, day), "Weekly groceries");
            Add(cash, Food, Between(12, 28), Day(month, 7), "Lunch with colleagues");
            Add(card, Entertainment, Between(18, 60), Day(month, 21), m % 2 == 0 ? "Cinema" : "Concert tickets");
            if (m % 3 != 1)
                Add(card, Shopping, Between(40, 190), Day(month, 17), m % 3 == 0 ? "Clothes" : "Home supplies");
            if (m % 2 == 0)
                Add(cash, Health, Between(15, 75), Day(month, 13), "Pharmacy");

            // Money set aside: from Bank to Savings would be a transfer (not supported, D-95),
            // so savings grow through interest only
        }

        context.Transactions.AddRange(rows);
        await context.SaveChangesAsync();
    }
}

using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Tests;

// The home page: visitors get the landing page, logged-in users their Dashboard (D-77, D-87)
public class HomeTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private const int Salary = 1, Food = 5, Rent = 6;   // built-in category IDs (D-33)

    // The Dashboard always shows the current month, so these dates follow today's
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);
    private static readonly DateOnly ThisMonth = new(Today.Year, Today.Month, 1);

    private int CashWalletOf(string email) =>
        _factory.WithDb(db => db.Wallets.Single(w => w.User.Email == email && w.Name == "Cash").Id);

    private void AddTransactions(params (int WalletId, int CategoryId, decimal Amount, DateOnly Date, string Description)[] rows) =>
        _factory.WithDb(db =>
        {
            foreach (var r in rows)
                db.Transactions.Add(new Transaction { WalletId = r.WalletId, CategoryId = r.CategoryId, Amount = r.Amount, Date = r.Date, Description = r.Description });
            return db.SaveChanges();
        });

    [Fact]
    public async Task Visitor_SeesTheLandingPage()
    {
        var html = await TestClients.Anonymous(_factory).GetStringAsync("/");

        Assert.Contains("Know where your money goes", html);
        Assert.Contains("href=\"/Identity/Account/Register\"", html);
        Assert.Contains("href=\"/Identity/Account/Login\"", html);
    }

    [Fact]
    public async Task LoggedInUser_SeesTheDashboard_NotSignUpOrLogIn()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/");

        Assert.Contains("<h1>Dashboard</h1>", html);
        Assert.Contains("aria-current=\"page\">Dashboard", html);   // highlighted in the navbar
        Assert.DoesNotContain("href=\"/Identity/Account/Register\"", html);
        Assert.DoesNotContain("href=\"/Identity/Account/Login\"", html);
    }

    [Fact]
    public async Task Dashboard_ShowsThisMonthsNumbers_AndTheTotalBalance()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Bank", ["Type"] = "1", ["InitialBalance"] = "1000" });
        var cash = CashWalletOf("a@test.com");
        AddTransactions(
            (cash, Salary, 2000m, ThisMonth, "Pay"),
            (cash, Rent, 700m, ThisMonth, "Rent"),
            (cash, Food, 100m, ThisMonth, "Groceries"),
            (cash, Food, 50m, ThisMonth.AddMonths(-1), "Last month's lunch"));   // in the balance, not in this month

        var html = await client.GetStringAsync("/");

        Assert.Contains("2,150.00 €", html);              // total: 1,000 + 2,000 − 700 − 100 − 50
        Assert.Contains("Across 2 wallets", html);
        Assert.Contains("&#x2B;2,000.00 €", html);        // this month's income ("+" is written &#x2B;)
        Assert.Contains("1 transaction<", html);
        Assert.Contains("−800.00 €", html);          // this month's expenses
        Assert.Contains("Across 2 categories", html);
        Assert.Contains("&#x2B;1,200.00 €", html);        // net
        Assert.Contains("id=\"expense-chart\"", html);
    }

    [Fact]
    public async Task Dashboard_LatestTransactions_AreTheNewest5()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        AddTransactions(Enumerable.Range(1, 7)
            .Select(i => (cash, Food, (decimal)i, ThisMonth.AddMonths(-1).AddDays(i), $"Purchase {i}"))
            .ToArray());

        var html = await client.GetStringAsync("/");

        Assert.Contains("Purchase 7", html);
        Assert.Contains("Purchase 3", html);
        Assert.DoesNotContain("Purchase 2", html);
        Assert.True(html.IndexOf("Purchase 7") < html.IndexOf("Purchase 6"));   // newest first
        Assert.Contains("No expenses yet this month.", html);   // all of them were last month
    }

    [Fact]
    public async Task Dashboard_ForANewUser_ShowsEmptyStates()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/");

        Assert.Contains("No expenses yet this month.", html);
        Assert.Contains("No transactions yet.", html);
        Assert.Contains("Across 1 wallet<", html);   // the default Cash wallet
        Assert.DoesNotContain("chart.umd.min.js", html);
    }

    [Fact]
    public async Task Dashboard_NeverShowsOtherUsersData()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await TestClients.PostFormAsync(alice, "/Wallets/Create", new() { ["Name"] = "Savings", ["Type"] = "2", ["InitialBalance"] = "9999" });
        AddTransactions((CashWalletOf("alice@test.com"), Salary, 4321m, ThisMonth, "Alice's salary"));

        var html = await bob.GetStringAsync("/");

        Assert.DoesNotContain("Alice", html);
        Assert.DoesNotContain("9,999", html);
        Assert.DoesNotContain("4,321", html);
    }

    [Fact]
    public async Task Dashboard_CardsLinkToTheirDetails()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var from = ThisMonth.ToString("yyyy-MM-dd");

        var html = await client.GetStringAsync("/");

        Assert.Contains("href=\"/Wallets\"", html);
        Assert.Contains($"href=\"/Transactions?from={from}&amp;to=", html);
        Assert.Contains("type=Income", html);
        Assert.Contains("type=Expense", html);
        Assert.Contains("href=\"/Reports\"", html);
    }
}

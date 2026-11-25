using System.Net;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Tests;

// The Reports page, used through HTTP like a browser would (D-80, D-100).
// Custom periods with fixed dates keep the tests independent of today's date.
public class ReportsTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private const int Salary = 1, Food = 5, Rent = 6;   // built-in category IDs (D-33)
    private const string October = "/Reports?period=custom&from=2026-10-01&to=2026-10-31";

    private int CashWalletOf(string email) =>
        _factory.WithDb(db => db.Wallets.Single(w => w.User.Email == email && w.Name == "Cash").Id);

    private void AddTransactions(params (int WalletId, int CategoryId, decimal Amount, DateOnly Date)[] rows) =>
        _factory.WithDb(db =>
        {
            foreach (var r in rows)
                db.Transactions.Add(new Transaction { WalletId = r.WalletId, CategoryId = r.CategoryId, Amount = r.Amount, Date = r.Date });
            return db.SaveChanges();
        });

    [Fact]
    public async Task AnonymousVisitor_IsSentToLogin()
    {
        var response = await TestClients.Anonymous(_factory).GetAsync("/Reports");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Report_ShowsTotalsAndTheCategoryTable()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        AddTransactions(
            (cash, Salary, 2970m, new DateOnly(2026, 10, 15)),
            (cash, Rent, 780m, new DateOnly(2026, 10, 14)),
            (cash, Food, 220m, new DateOnly(2026, 10, 21)),
            (cash, Food, 999m, new DateOnly(2026, 11, 2)));   // outside October

        var html = await client.GetStringAsync(October);

        // ASP.NET always writes "+" as &#x2B; in HTML; the browser shows "+"
        Assert.Contains("&#x2B;2,970.00 €", html);   // income
        Assert.Contains("\u22121,000.00 €", html);   // expenses: 780 + 220
        Assert.Contains("&#x2B;1,970.00 €", html);   // net
        Assert.Contains("78.0%", html);         // Rent's share
        Assert.Contains("22.0%", html);         // Food's share
        Assert.Contains("1 Oct 2026 – 31 Oct 2026", html);
        Assert.Contains("chart.umd.min.js", html);   // the chart is drawn
    }

    [Fact]
    public async Task NoExpenses_ShowsAMessageInsteadOfAChart()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync(October);

        Assert.Contains("No expenses in this period.", html);
        Assert.DoesNotContain("chart.umd.min.js", html);
    }

    [Fact]
    public async Task WalletFilter_CountsOnlyThatWallet()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Bank", ["Type"] = "1", ["InitialBalance"] = "0" });
        var bank = _factory.WithDb(db => db.Wallets.Single(w => w.Name == "Bank").Id);
        AddTransactions(
            (CashWalletOf("a@test.com"), Food, 40m, new DateOnly(2026, 10, 3)),
            (bank, Food, 60m, new DateOnly(2026, 10, 4)));

        var html = await client.GetStringAsync($"{October}&walletId={bank}");

        Assert.Contains("\u221260.00 €", html);
        Assert.DoesNotContain("\u2212100.00 €", html);
    }

    [Fact]
    public async Task OtherUsersTransactions_AreNeverCounted()
    {
        await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        var aliceCash = CashWalletOf("alice@test.com");
        AddTransactions((aliceCash, Salary, 5000m, new DateOnly(2026, 10, 1)));

        var html = await bob.GetStringAsync(October);
        var htmlWithAlicesWallet = await bob.GetStringAsync($"{October}&walletId={aliceCash}");

        // Bob's totals are all zero, even when he asks for Alice's wallet (D-60)
        Assert.DoesNotContain("5,000.00", html);
        Assert.DoesNotContain("5,000.00", htmlWithAlicesWallet);
    }

    [Fact]
    public async Task ChartData_CantBreakOutOfThePage()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Categories/Create",
            new() { ["Name"] = "</script><script>alert(1)</script>", ["Type"] = "1", ["Icon"] = "tag" });
        var evil = _factory.WithDb(db => db.Categories.Single(c => c.Name.StartsWith("</script>")).Id);
        AddTransactions((CashWalletOf("a@test.com"), evil, 10m, new DateOnly(2026, 10, 5)));

        var html = await client.GetStringAsync(October);

        // The name is in the chart data, but with < and > escaped, so it can't close the <script> tag (D-63, D-81)
        Assert.Contains("\\u003C/script\\u003E", html);
        Assert.DoesNotContain("<script>alert(1)", html);
    }

    [Fact]
    public async Task PeriodButtons_KeepTheChosenWallet()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");

        var html = await client.GetStringAsync($"/Reports?walletId={cash}");

        Assert.Contains($"href=\"/Reports?period=lastMonth&amp;walletId={cash}\"", html);
        Assert.Contains("aria-current=\"true\" href=\"/Reports?period=thisMonth", html);   // this month is the default
    }
}

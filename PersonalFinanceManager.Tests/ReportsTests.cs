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
        Assert.Contains("id=\"expense-chart\"", html);   // the doughnut is drawn
    }

    [Fact]
    public async Task NoExpenses_ShowsAMessageInsteadOfAChart()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync(October);

        Assert.Contains("No expenses in this period.", html);
        Assert.DoesNotContain("id=\"expense-chart\"", html);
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

    // ---------- Monthly sections (D-86) ----------

    [Fact]
    public async Task MonthlyTable_ShowsSixMonthsEndingWithThePeriod()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        AddTransactions(
            (cash, Salary, 2840m, new DateOnly(2026, 5, 15)),
            (cash, Rent, 780m, new DateOnly(2026, 5, 14)),
            (cash, Salary, 2970m, new DateOnly(2026, 10, 15)));

        var html = await client.GetStringAsync(October);

        Assert.Contains("May – Oct 2026", html);
        Assert.Contains("&#x2B;2,060.00 €", html);   // May's net: 2840 − 780
        Assert.Contains("id=\"monthly-chart\"", html);
    }

    [Fact]
    public async Task BalanceTable_StartsFromTheWalletsStartingBalances()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Bank", ["Type"] = "1", ["InitialBalance"] = "1000" });
        var bank = _factory.WithDb(db => db.Wallets.Single(w => w.Name == "Bank").Id);
        AddTransactions(
            (bank, Salary, 500m, new DateOnly(2026, 6, 1)),
            (CashWalletOf("a@test.com"), Food, 40m, new DateOnly(2026, 6, 2)));

        var all = await client.GetStringAsync(October);
        var bankOnly = await client.GetStringAsync($"{October}&walletId={bank}");

        // Cash starts at 0, Bank at 1,000. The history starts in June, the month of the first
        // transaction; June to October all end at 1,000 + 500 − 40
        Assert.Contains("1,460.00 €", all);
        Assert.Contains("1,500.00 €", bankOnly);       // only the Bank wallet
        Assert.DoesNotContain("1,460.00 €", bankOnly);
        Assert.DoesNotContain("<td>May</td>", all.Substring(all.IndexOf("h-line")));   // nothing before June
    }

    [Fact]
    public async Task NoTransactionsInTheMonths_ShowsAMessageInsteadOfBars()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync(October);

        Assert.Contains("No transactions in these months.", html);
        Assert.Contains("No transactions yet, so there is no history to show.", html);
        Assert.DoesNotContain("id=\"balance-chart\"", html);
    }

    [Fact]
    public async Task OtherUsersWallets_AreNotInTheBalance()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await TestClients.PostFormAsync(alice, "/Wallets/Create", new() { ["Name"] = "Savings", ["Type"] = "2", ["InitialBalance"] = "7777" });

        var html = await bob.GetStringAsync(October);

        Assert.DoesNotContain("7,777", html);
    }

    [Fact]
    public async Task NewUser_HistoryStartsWithTheirFirstTransactionMonth()
    {
        // The situation from the bug report: a wallet with a starting balance and transactions, all in one month
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Bank", ["Type"] = "1", ["InitialBalance"] = "3000" });
        var bank = _factory.WithDb(db => db.Wallets.Single(w => w.Name == "Bank").Id);
        AddTransactions((bank, Salary, 1200m, new DateOnly(2026, 10, 5)), (bank, Food, 320m, new DateOnly(2026, 10, 12)));

        var html = await client.GetStringAsync(October);
        var monthly = html.Substring(html.IndexOf("h-bar"), html.IndexOf("h-line") - html.IndexOf("h-bar"));
        var balance = html.Substring(html.IndexOf("h-line"));

        // Only October, in both monthly cards: no empty May–September, no 3,000 € "history"
        Assert.Contains("<td>Oct</td>", monthly);
        Assert.DoesNotContain("<td>Sep</td>", monthly);
        Assert.Contains("3,880.00 €", balance);
        Assert.DoesNotContain("3,000.00 €", balance);
        Assert.DoesNotContain("<td>Sep</td>", balance);
        // The card still names the 6-month window it looked at
        Assert.Contains("May – Oct 2026", monthly);
    }

    [Fact]
    public async Task ZeroIsShownWithoutASign()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        AddTransactions((CashWalletOf("a@test.com"), Salary, 100m, new DateOnly(2026, 10, 5)));

        var html = await client.GetStringAsync(October);

        Assert.Contains(">0.00 €<", html);            // October's expenses
        Assert.DoesNotContain("&#x2B;0.00 €", html);
    }

    [Fact]
    public async Task AWalletAddedLater_CountsInTheBalanceOnlyFromThatMonth()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Savings", ["Type"] = "2", ["InitialBalance"] = "5000" });
        _factory.WithDb(db =>
        {
            // Pretend Cash was added in May and Savings in mid-September (D-88)
            db.Wallets.Single(w => w.Id == cash).CreatedAt = new DateTime(2026, 5, 1, 9, 0, 0, DateTimeKind.Utc);
            db.Wallets.Single(w => w.Name == "Savings").CreatedAt = new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc);
            return db.SaveChanges();
        });
        AddTransactions((cash, Salary, 100m, new DateOnly(2026, 6, 1)));

        var balance = await client.GetStringAsync(October);
        balance = balance.Substring(balance.IndexOf("h-line"));

        // August: Cash only (100 €); September: Savings joins (5,100 €, a change of +5,000)
        Assert.Contains("<td>Aug</td>", balance);
        Assert.Contains("5,100.00 €", balance);
        Assert.Contains("&#x2B;5,000.00 €", balance);
        Assert.DoesNotContain("<td>Apr</td>", balance);   // before Cash was added
    }
}

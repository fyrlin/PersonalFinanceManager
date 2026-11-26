using System.Net;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Tests;

// The Transactions pages, used through HTTP like a browser would (D-100). Every test gets its own app and database.
public class TransactionsTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private const int Salary = 1, Food = 5, Transport = 8;   // built-in category IDs (D-33)

    private static Dictionary<string, string> TxForm(int walletId, int categoryId, string amount = "12.50",
        string date = "2026-11-10", string description = "") => new()
    {
        ["Amount"] = amount,
        ["Date"] = date,
        ["WalletId"] = walletId.ToString(),
        ["CategoryId"] = categoryId.ToString(),
        ["Description"] = description
    };

    private Task<HttpResponseMessage> AddAsync(HttpClient client, int walletId, int categoryId, string amount = "12.50",
        string date = "2026-11-10", string description = "") =>
        TestClients.PostFormAsync(client, "/Transactions/Create", TxForm(walletId, categoryId, amount, date, description));

    // The user's default Cash wallet, created at sign-up (D-30)
    private int CashWalletOf(string email) =>
        _factory.WithDb(db => db.Wallets.Single(w => w.User.Email == email && w.Name == "Cash").Id);

    private int TransactionId(string description) =>
        _factory.WithDb(db => db.Transactions.Single(t => t.Description == description).Id);

    // ---------- Login required (D-62) ----------

    [Theory]
    [InlineData("/Transactions")]
    [InlineData("/Transactions/Create")]
    [InlineData("/Transactions/Edit/1")]
    [InlineData("/Transactions/Delete/1")]
    public async Task AnonymousVisitor_IsSentToLogin(string url)
    {
        var response = await TestClients.Anonymous(_factory).GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    // ---------- List and Create ----------

    [Fact]
    public async Task NewUser_SeesTheEmptyState()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/Transactions");

        Assert.Contains("No transactions yet", html);
    }

    [Fact]
    public async Task Create_SavesTheTransactionAndShowsItInTheList()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");

        var response = await AddAsync(client, cash, Food, "54.80", description: "Weekly groceries");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = await client.GetStringAsync("/Transactions");
        Assert.Contains("Weekly groceries", html);
        Assert.Contains("−54.80 €", html);   // expenses are shown with a minus sign
        Assert.Contains("10 Nov 2026", html);
        var saved = _factory.WithDb(db => db.Transactions.Single());
        Assert.True(saved.CreatedAt > DateTime.UtcNow.AddMinutes(-5));   // set by the server (D-39)
    }

    [Fact]
    public async Task Create_ChangesTheWalletBalance()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");

        await AddAsync(client, cash, Salary, "1000");
        await AddAsync(client, cash, Food, "54.80");

        Assert.Contains("945.20 €", await client.GetStringAsync("/Wallets"));
    }

    [Fact]
    public async Task Create_PreselectsTheWalletFromTheLink()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Bank", ["Type"] = "1", ["InitialBalance"] = "0" });
        var bank = _factory.WithDb(db => db.Wallets.Single(w => w.Name == "Bank").Id);

        var html = await client.GetStringAsync($"/Transactions/Create?walletId={bank}");

        Assert.Contains($"<option selected=\"selected\" value=\"{bank}\">Bank</option>", html);
    }

    [Theory]
    [InlineData("0", "Enter an amount greater than 0.")]
    [InlineData("-5", "Enter an amount greater than 0.")]
    [InlineData("", "Enter an amount greater than 0.")]
    [InlineData("12.345", "Use at most 2 decimal places.")]
    public async Task Create_RefusesABadAmount(string amount, string message)
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await AddAsync(client, CashWalletOf("a@test.com"), Food, amount);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
        Assert.Equal(0, _factory.WithDb(db => db.Transactions.Count()));
    }

    [Fact]
    public async Task Create_NeedsACategory()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var form = TxForm(CashWalletOf("a@test.com"), Food);
        form["CategoryId"] = "";

        var response = await TestClients.PostFormAsync(client, "/Transactions/Create", form);

        Assert.Contains("Choose a category so this shows up in your reports.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_WithoutAnyWallet_AsksForAWalletFirst()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        await TestClients.PostFormAsync(client, $"/Wallets/Delete/{cash}", new(), tokenPage: "/Wallets/Create");

        var html = await client.GetStringAsync("/Transactions/Create");

        Assert.Contains("You need a wallet before you can add a transaction.", html);
    }

    [Fact]
    public async Task Description_IsShownAsText_NeverRunAsCode()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        await AddAsync(client, CashWalletOf("a@test.com"), Food, description: "<script>alert(1)</script> Café Ünder Храна");
        var html = await client.GetStringAsync("/Transactions");

        // Encoded, so the browser shows it instead of running it (D-63)…
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>alert(1)", html);
        // …while letters of other alphabets stay readable (Program.cs: UnicodeRanges.All)
        Assert.Contains("Café Ünder Храна", html);
    }

    // ---------- Edit and Delete ----------

    [Fact]
    public async Task Edit_ChangesEverything_IncludingTheWallet()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Bank", ["Type"] = "1", ["InitialBalance"] = "0" });
        var bank = _factory.WithDb(db => db.Wallets.Single(w => w.Name == "Bank").Id);
        await AddAsync(client, CashWalletOf("a@test.com"), Food, "10", description: "Lunch");
        var id = TransactionId("Lunch");

        var response = await TestClients.PostFormAsync(client, $"/Transactions/Edit/{id}",
            TxForm(bank, Transport, "32.00", "2026-10-19", "Monthly pass"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var t = _factory.WithDb(db => db.Transactions.Single(x => x.Id == id));
        Assert.Equal((bank, Transport, 32.00m, new DateOnly(2026, 10, 19), "Monthly pass"),
            (t.WalletId, t.CategoryId, t.Amount, t.Date, t.Description));
    }

    [Fact]
    public async Task Edit_ShowsTheCurrentValues()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await AddAsync(client, CashWalletOf("a@test.com"), Food, "54.8", description: "Lunch");

        var html = await client.GetStringAsync($"/Transactions/Edit/{TransactionId("Lunch")}");

        Assert.Contains("value=\"54.80\"", html);   // always 2 decimals in the amount box
        Assert.Contains("value=\"Lunch\"", html);
    }

    [Fact]
    public async Task Delete_RemovesTheTransaction_AndThenTheWalletCanBeDeleted()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        await AddAsync(client, cash, Food, description: "Lunch");

        var response = await TestClients.PostFormAsync(client, $"/Transactions/Delete/{TransactionId("Lunch")}", new());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(0, _factory.WithDb(db => db.Transactions.Count()));
        Assert.Contains("Are you sure?", await client.GetStringAsync($"/Wallets/Delete/{cash}"));   // no longer blocked (D-37)
    }

    // ---------- Filters and pages ----------

    [Fact]
    public async Task Filters_NarrowTheList()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        await TestClients.PostFormAsync(client, "/Wallets/Create", new() { ["Name"] = "Bank", ["Type"] = "1", ["InitialBalance"] = "0" });
        var bank = _factory.WithDb(db => db.Wallets.Single(w => w.Name == "Bank").Id);
        await AddAsync(client, bank, Salary, "2650", "2026-10-15", "October salary");
        await AddAsync(client, cash, Food, "20", "2026-10-21", "Groceries");
        await AddAsync(client, cash, Transport, "32", "2026-11-02", "Bus pass");

        async Task<string> List(string query) => await client.GetStringAsync("/Transactions" + query);

        var byWallet = await List($"?walletId={bank}");
        Assert.Contains("October salary", byWallet);
        Assert.DoesNotContain("Groceries", byWallet);

        var byType = await List("?type=Expense");
        Assert.DoesNotContain("October salary", byType);
        Assert.Contains("Groceries", byType);
        Assert.Contains("Bus pass", byType);

        var byPeriod = await List("?from=2026-10-01&to=2026-10-31");   // both ends included (D-41)
        Assert.Contains("October salary", byPeriod);
        Assert.Contains("Groceries", byPeriod);
        Assert.DoesNotContain("Bus pass", byPeriod);

        var byCategory = await List($"?categoryId={Transport}");
        Assert.Contains("Bus pass", byCategory);
        Assert.DoesNotContain("Groceries", byCategory);

        var nothing = await List("?from=2020-01-01&to=2020-01-31");
        Assert.Contains("No transactions match these filters", nothing);
    }

    [Fact]
    public async Task List_IsNewestFirst_And20PerPage()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var cash = CashWalletOf("a@test.com");
        _factory.WithDb(db =>
        {
            for (var day = 1; day <= 25; day++)
                db.Transactions.Add(new Transaction { WalletId = cash, CategoryId = Food, Amount = day, Date = new DateOnly(2026, 10, day), Description = $"Day {day:00}" });
            return db.SaveChanges();
        });

        var page1 = await client.GetStringAsync("/Transactions");
        var page2 = await client.GetStringAsync("/Transactions?page=2");

        Assert.Contains("Showing 1–20 of 25 transactions", page1);
        Assert.True(page1.IndexOf("Day 25") < page1.IndexOf("Day 24"));   // newest first
        Assert.DoesNotContain("Day 05", page1);
        Assert.Contains("Showing 21–25 of 25 transactions", page2);
        Assert.Contains("Day 01", page2);
    }

    // ---------- Ownership: user B can never see or change user A's transactions (D-60) ----------

    [Fact]
    public async Task OtherUsersTransaction_IsNotInTheList()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await AddAsync(alice, CashWalletOf("alice@test.com"), Food, description: "Alice's lunch");

        var html = await bob.GetStringAsync("/Transactions");

        Assert.DoesNotContain("Alice", html);
        Assert.Contains("No transactions yet", html);
    }

    [Fact]
    public async Task OtherUsersWallet_InTheFilter_ShowsNothing()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        var aliceCash = CashWalletOf("alice@test.com");
        await AddAsync(alice, aliceCash, Food, description: "Alice's lunch");

        var html = await bob.GetStringAsync($"/Transactions?walletId={aliceCash}");

        Assert.DoesNotContain("Alice", html);
    }

    [Theory]
    [InlineData("/Transactions/Edit/{0}")]
    [InlineData("/Transactions/Delete/{0}")]
    public async Task OtherUsersTransaction_PagesAreNotFound(string urlFormat)
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await AddAsync(alice, CashWalletOf("alice@test.com"), Food, description: "Alice's lunch");

        var response = await bob.GetAsync(string.Format(urlFormat, TransactionId("Alice's lunch")));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OtherUsersTransaction_CantBeEditedOrDeleted()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await AddAsync(alice, CashWalletOf("alice@test.com"), Food, "10", description: "Alice's lunch");
        var id = TransactionId("Alice's lunch");

        var edit = await TestClients.PostFormAsync(bob, $"/Transactions/Edit/{id}",
            TxForm(CashWalletOf("bob@test.com"), Food, "999"), tokenPage: "/Transactions/Create");
        var delete = await TestClients.PostFormAsync(bob, $"/Transactions/Delete/{id}", new(), tokenPage: "/Transactions/Create");

        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(10m, _factory.WithDb(db => db.Transactions.Single(t => t.Id == id).Amount));
    }

    [Fact]
    public async Task CantAddATransactionToSomeoneElsesWallet()
    {
        await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");

        var response = await AddAsync(bob, CashWalletOf("alice@test.com"), Food);

        Assert.Contains("Choose one of your wallets.", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, _factory.WithDb(db => db.Transactions.Count()));
    }

    [Fact]
    public async Task CantUseSomeoneElsesCategory()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await TestClients.PostFormAsync(alice, "/Categories/Create", new() { ["Name"] = "Alice's hobby", ["Type"] = "1", ["Icon"] = "tag" });
        var aliceCategory = _factory.WithDb(db => db.Categories.Single(c => c.Name == "Alice's hobby").Id);

        var response = await AddAsync(bob, CashWalletOf("bob@test.com"), aliceCategory);

        Assert.Contains("Choose one of your categories.", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, _factory.WithDb(db => db.Transactions.Count()));
    }

    [Fact]
    public async Task CantMoveMyTransactionIntoSomeoneElsesWallet()
    {
        await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await AddAsync(bob, CashWalletOf("bob@test.com"), Food, description: "Bob's lunch");
        var id = TransactionId("Bob's lunch");

        var response = await TestClients.PostFormAsync(bob, $"/Transactions/Edit/{id}", TxForm(CashWalletOf("alice@test.com"), Food));

        Assert.Contains("Choose one of your wallets.", await response.Content.ReadAsStringAsync());
        Assert.Equal(CashWalletOf("bob@test.com"), _factory.WithDb(db => db.Transactions.Single(t => t.Id == id).WalletId));
    }
}

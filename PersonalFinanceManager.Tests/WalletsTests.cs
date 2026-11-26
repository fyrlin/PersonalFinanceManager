using System.Net;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Tests;

// The Wallets pages, used through HTTP like a browser would (D-100).
// xUnit creates a new instance for every test, so every test gets its own app and empty database.
public class WalletsTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static Dictionary<string, string> WalletForm(string name, string type = "1", string initialBalance = "0") => new()
    {
        ["Name"] = name,
        ["Type"] = type,               // WalletType as a number: Cash 0, Bank 1, Savings 2, Card 3
        ["InitialBalance"] = initialBalance,
        ["Description"] = ""
    };

    private Task<HttpResponseMessage> CreateWalletAsync(HttpClient client, string name, string initialBalance = "0") =>
        TestClients.PostFormAsync(client, "/Wallets/Create", WalletForm(name, initialBalance: initialBalance));

    private int WalletId(string name) =>
        _factory.WithDb(db => db.Wallets.Single(w => w.Name == name).Id);

    // ---------- Login required (D-62) ----------

    [Theory]
    [InlineData("/Wallets")]
    [InlineData("/Wallets/Create")]
    [InlineData("/Wallets/Edit/1")]
    [InlineData("/Wallets/Delete/1")]
    public async Task AnonymousVisitor_IsSentToLogin(string url)
    {
        var client = TestClients.Anonymous(_factory);

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    // ---------- List and Create ----------

    [Fact]
    public async Task NewUser_HasTheDefaultCashWallet()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/Wallets");

        Assert.Contains("Cash", html);
        Assert.Contains("1 wallet", html);
    }

    [Fact]
    public async Task Create_AddsTheWalletAndRedirectsToTheList()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await CreateWalletAsync(client, "Revolut", "250");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Wallets", response.Headers.Location!.OriginalString);

        var html = await client.GetStringAsync("/Wallets");
        Assert.Contains("Revolut", html);
        Assert.Contains("250.00 €", html);
    }

    [Fact]
    public async Task Create_WithoutName_ShowsTheFormAgainAndSavesNothing()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await CreateWalletAsync(client, "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The Name field is required.", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, _factory.WithDb(db => db.Wallets.Count()));   // only the default Cash wallet
    }

    // ---------- Edit and Delete ----------

    [Fact]
    public async Task Edit_ChangesTheWallet()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateWalletAsync(client, "Revolut");
        var id = WalletId("Revolut");

        var response = await TestClients.PostFormAsync(client, $"/Wallets/Edit/{id}", WalletForm("Revolut Metal", "3", "99.50"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var wallet = _factory.WithDb(db => db.Wallets.Single(w => w.Id == id));
        Assert.Equal("Revolut Metal", wallet.Name);
        Assert.Equal(WalletType.Card, wallet.Type);
        Assert.Equal(99.50m, wallet.InitialBalance);
    }

    [Fact]
    public async Task Delete_RemovesAWalletWithoutTransactions()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateWalletAsync(client, "Old wallet");
        var id = WalletId("Old wallet");

        var response = await TestClients.PostFormAsync(client, $"/Wallets/Delete/{id}", new());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(_factory.WithDb(db => db.Wallets.Any(w => w.Id == id)));
    }

    [Fact]
    public async Task Delete_IsRefusedWhileTheWalletHasTransactions()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateWalletAsync(client, "Busy wallet");
        var id = WalletId("Busy wallet");
        _factory.WithDb(db =>
        {
            db.Transactions.Add(new Transaction { WalletId = id, CategoryId = 5, Amount = 12.30m, Date = new DateOnly(2026, 11, 1) });
            return db.SaveChanges();
        });

        var response = await TestClients.PostFormAsync(client, $"/Wallets/Delete/{id}", new(), tokenPage: "/Wallets/Create");

        // Sent back to the Delete page, which explains why, and the wallet is still there (D-37)
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Wallets/Delete/{id}", response.Headers.Location!.OriginalString);
        Assert.True(_factory.WithDb(db => db.Wallets.Any(w => w.Id == id)));
        Assert.Contains("can&#x27;t be deleted yet", await client.GetStringAsync($"/Wallets/Delete/{id}"));
    }

    [Fact]
    public async Task Balance_CountsTheWalletsTransactions()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateWalletAsync(client, "Revolut", "100");
        var id = WalletId("Revolut");
        _factory.WithDb(db =>
        {
            db.Transactions.AddRange(
                new Transaction { WalletId = id, CategoryId = 1, Amount = 50m, Date = new DateOnly(2026, 11, 1) },     // Salary
                new Transaction { WalletId = id, CategoryId = 5, Amount = 30.25m, Date = new DateOnly(2026, 11, 2) }); // Food
            return db.SaveChanges();
        });

        var html = await client.GetStringAsync("/Wallets");

        Assert.Contains("119.75 €", html);
    }

    // ---------- Ownership: user B can never see or change user A's wallet (D-60) ----------

    [Fact]
    public async Task OtherUsersWallet_IsNotInTheList()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateWalletAsync(alice, "Alice's savings");

        var html = await bob.GetStringAsync("/Wallets");

        Assert.DoesNotContain("Alice", html);
        Assert.Contains("1 wallet", html);   // just Bob's own Cash wallet
    }

    [Theory]
    [InlineData("/Wallets/Edit/{0}")]
    [InlineData("/Wallets/Delete/{0}")]
    public async Task OtherUsersWallet_PagesAreNotFound(string urlFormat)
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateWalletAsync(alice, "Alice's savings");
        var url = string.Format(urlFormat, WalletId("Alice's savings"));

        var response = await bob.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OtherUsersWallet_CantBeEdited()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateWalletAsync(alice, "Alice's savings");
        var id = WalletId("Alice's savings");

        var response = await TestClients.PostFormAsync(bob, $"/Wallets/Edit/{id}", WalletForm("Hacked"), tokenPage: "/Wallets/Create");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Alice's savings", _factory.WithDb(db => db.Wallets.Single(w => w.Id == id).Name));
    }

    [Fact]
    public async Task OtherUsersWallet_CantBeDeleted()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateWalletAsync(alice, "Alice's savings");
        var id = WalletId("Alice's savings");

        var response = await TestClients.PostFormAsync(bob, $"/Wallets/Delete/{id}", new(), tokenPage: "/Wallets/Create");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(_factory.WithDb(db => db.Wallets.Any(w => w.Id == id)));
    }

    [Fact]
    public async Task Create_IgnoresAUserIdSentWithTheForm()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        var aliceId = _factory.WithDb(db => db.Users.Single(u => u.Email == "alice@test.com").Id);

        // Bob adds a UserId field by hand, trying to create the wallet in Alice's name (D-51)
        var form = WalletForm("Planted wallet");
        form["UserId"] = aliceId;
        await TestClients.PostFormAsync(bob, "/Wallets/Create", form);

        var owner = _factory.WithDb(db => db.Wallets.Include(w => w.User).Single(w => w.Name == "Planted wallet").User.Email);
        Assert.Equal("bob@test.com", owner);
    }
}

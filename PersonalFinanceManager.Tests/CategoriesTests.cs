using System.Net;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Tests;

// The Categories pages, used through HTTP like a browser would (D-100). Every test gets its own app and database.
public class CategoriesTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private const string Income = "0", Expense = "1";   // TransactionType as a number

    private static Dictionary<string, string> CategoryForm(string name, string type = Expense, string icon = "tag") => new()
    {
        ["Name"] = name,
        ["Type"] = type,
        ["Icon"] = icon,
        ["Description"] = ""
    };

    private Task<HttpResponseMessage> CreateCategoryAsync(HttpClient client, string name, string type = Expense, string icon = "tag") =>
        TestClients.PostFormAsync(client, "/Categories/Create", CategoryForm(name, type, icon));

    private int CategoryId(string name) =>
        _factory.WithDb(db => db.Categories.Single(c => c.Name == name).Id);

    // Adds a transaction using this category, in the user's first wallet (the Transactions pages come in phase 5)
    private void UseCategory(int categoryId) => _factory.WithDb(db =>
    {
        var walletId = db.Wallets.First().Id;
        db.Transactions.Add(new Transaction { WalletId = walletId, CategoryId = categoryId, Amount = 9.99m, Date = new DateOnly(2026, 11, 1) });
        return db.SaveChanges();
    });

    // ---------- Login required (D-62) ----------

    [Theory]
    [InlineData("/Categories")]
    [InlineData("/Categories/Create")]
    [InlineData("/Categories/Edit/13")]
    [InlineData("/Categories/Delete/13")]
    public async Task AnonymousVisitor_IsSentToLogin(string url)
    {
        var response = await TestClients.Anonymous(_factory).GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    // ---------- List and Create ----------

    [Fact]
    public async Task List_ShowsTheBuiltInCategories()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/Categories");

        Assert.Contains("Salary", html);
        Assert.Contains("Entertainment", html);
        Assert.Contains("apple.svg", html);   // Food's icon (D-82)
    }

    [Fact]
    public async Task Create_AddsAnOwnCategory()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await CreateCategoryAsync(client, "Subscriptions", Expense, "card");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var category = _factory.WithDb(db => db.Categories.Include(c => c.User).Single(c => c.Name == "Subscriptions"));
        Assert.Equal("a@test.com", category.User!.Email);
        Assert.Equal(TransactionType.Expense, category.Type);
        Assert.Equal("card", category.Icon);
    }

    [Fact]
    public async Task Create_PreselectsTheTypeFromTheLink()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/Categories/Create?type=Income");

        Assert.Contains("<option selected=\"selected\" value=\"0\">Income</option>", html);
    }

    [Theory]
    [InlineData("Food")]    // same as a built-in
    [InlineData("food")]    // upper/lower case doesn't matter
    [InlineData(" Food ")]  // spaces around are ignored
    public async Task Create_RefusesANameThatAlreadyExistsForTheType(string name)
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await CreateCategoryAsync(client, name, Expense);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("There is already an expense category called", await response.Content.ReadAsStringAsync());
        Assert.Equal(12, _factory.WithDb(db => db.Categories.Count()));
    }

    [Fact]
    public async Task Create_AllowsTheSameNameForTheOtherType()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        // "Food" exists as an expense; as income it's a different category
        var response = await CreateCategoryAsync(client, "Food", Income);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task Create_RefusesAnIconThatIsNotInTheList()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await CreateCategoryAsync(client, "Pets", Expense, "../../secret");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Pick an icon from the list.", await response.Content.ReadAsStringAsync());
    }

    // ---------- Built-in categories are read-only (D-32) ----------

    [Theory]
    [InlineData("/Categories/Edit/5")]
    [InlineData("/Categories/Delete/5")]
    public async Task BuiltInCategory_PagesAreNotFound(string url)
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task BuiltInCategory_CantBeChangedOrDeletedWithAHandMadePost()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var edit = await TestClients.PostFormAsync(client, "/Categories/Edit/5", CategoryForm("Groceries"), tokenPage: "/Categories/Create");
        var delete = await TestClients.PostFormAsync(client, "/Categories/Delete/5", new(), tokenPage: "/Categories/Create");

        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal("Food", _factory.WithDb(db => db.Categories.Single(c => c.Id == 5).Name));
    }

    // ---------- Edit and Delete ----------

    [Fact]
    public async Task Edit_ChangesNameTypeAndIcon_WhenUnused()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateCategoryAsync(client, "Pets");
        var id = CategoryId("Pets");

        var response = await TestClients.PostFormAsync(client, $"/Categories/Edit/{id}", CategoryForm("Pet sitting", Income, "heart"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var category = _factory.WithDb(db => db.Categories.Single(c => c.Id == id));
        Assert.Equal("Pet sitting", category.Name);
        Assert.Equal(TransactionType.Income, category.Type);
        Assert.Equal("heart", category.Icon);
    }

    [Fact]
    public async Task Edit_RefusesATypeChange_WhileTransactionsUseIt()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateCategoryAsync(client, "Pets", Expense);
        var id = CategoryId("Pets");
        UseCategory(id);

        var response = await TestClients.PostFormAsync(client, $"/Categories/Edit/{id}", CategoryForm("Pets", Income));

        // The form comes back with the reason, and nothing changed (D-35)
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The type can&#x27;t be changed", await response.Content.ReadAsStringAsync());
        Assert.Equal(TransactionType.Expense, _factory.WithDb(db => db.Categories.Single(c => c.Id == id).Type));
    }

    [Fact]
    public async Task Edit_StillRenames_WhileTransactionsUseIt()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateCategoryAsync(client, "Pets", Expense);
        var id = CategoryId("Pets");
        UseCategory(id);

        var response = await TestClients.PostFormAsync(client, $"/Categories/Edit/{id}", CategoryForm("Pet food", Expense));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("Pet food", _factory.WithDb(db => db.Categories.Single(c => c.Id == id).Name));
    }

    [Fact]
    public async Task Delete_RemovesAnUnusedCategory()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateCategoryAsync(client, "Pets");
        var id = CategoryId("Pets");

        var response = await TestClients.PostFormAsync(client, $"/Categories/Delete/{id}", new());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(_factory.WithDb(db => db.Categories.Any(c => c.Id == id)));
    }

    [Fact]
    public async Task Delete_IsRefusedWhileTransactionsUseIt()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await CreateCategoryAsync(client, "Pets");
        var id = CategoryId("Pets");
        UseCategory(id);

        var response = await TestClients.PostFormAsync(client, $"/Categories/Delete/{id}", new(), tokenPage: "/Categories/Create");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Categories/Delete/{id}", response.Headers.Location!.OriginalString);
        Assert.True(_factory.WithDb(db => db.Categories.Any(c => c.Id == id)));
        Assert.Contains("can&#x27;t be deleted yet", await client.GetStringAsync($"/Categories/Delete/{id}"));
    }

    // ---------- Ownership: user B can never see or change user A's categories (D-60) ----------

    [Fact]
    public async Task OtherUsersCategory_IsNotInTheList()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateCategoryAsync(alice, "Alice's hobby");

        var html = await bob.GetStringAsync("/Categories");

        Assert.DoesNotContain("Alice", html);
    }

    [Fact]
    public async Task OtherUsersCategoryName_IsFreeForMe()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateCategoryAsync(alice, "Pets");

        var response = await CreateCategoryAsync(bob, "Pets");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Theory]
    [InlineData("/Categories/Edit/{0}")]
    [InlineData("/Categories/Delete/{0}")]
    public async Task OtherUsersCategory_PagesAreNotFound(string urlFormat)
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateCategoryAsync(alice, "Alice's hobby");

        var response = await bob.GetAsync(string.Format(urlFormat, CategoryId("Alice's hobby")));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OtherUsersCategory_CantBeEditedOrDeleted()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        await CreateCategoryAsync(alice, "Alice's hobby");
        var id = CategoryId("Alice's hobby");

        var edit = await TestClients.PostFormAsync(bob, $"/Categories/Edit/{id}", CategoryForm("Hacked"), tokenPage: "/Categories/Create");
        var delete = await TestClients.PostFormAsync(bob, $"/Categories/Delete/{id}", new(), tokenPage: "/Categories/Create");

        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal("Alice's hobby", _factory.WithDb(db => db.Categories.Single(c => c.Id == id).Name));
    }

    [Fact]
    public async Task Create_IgnoresAUserIdSentWithTheForm()
    {
        await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        var aliceId = _factory.WithDb(db => db.Users.Single(u => u.Email == "alice@test.com").Id);

        var form = CategoryForm("Planted");
        form["UserId"] = aliceId;
        await TestClients.PostFormAsync(bob, "/Categories/Create", form);

        var owner = _factory.WithDb(db => db.Categories.Include(c => c.User).Single(c => c.Name == "Planted").User!.Email);
        Assert.Equal("bob@test.com", owner);
    }
}

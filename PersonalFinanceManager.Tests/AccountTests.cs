using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Tests;

// Identity's account pages as changed for this app (D-90): password, email, download and delete
public class AccountTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private const int Food = 5;

    private async Task<bool> PasswordIs(string email, string password)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        return user != null && await users.CheckPasswordAsync(user, password);
    }

    // A user with a wallet, a custom category and a transaction, so deleting has something to clean up
    private async Task<HttpClient> UserWithDataAsync(string email)
    {
        var client = await TestClients.RegisterAsync(_factory, email);
        await TestClients.PostFormAsync(client, "/Categories/Create", new() { ["Name"] = "Hobby", ["Type"] = "1", ["Icon"] = "tag" });
        var cash = _factory.WithDb(db => db.Wallets.Single(w => w.User.Email == email).Id);
        await TestClients.PostFormAsync(client, "/Transactions/Create", new()
        {
            ["Amount"] = "12.50", ["Date"] = "2026-11-01", ["WalletId"] = cash.ToString(), ["CategoryId"] = Food.ToString(), ["Description"] = $"{email} lunch"
        });
        return client;
    }

    [Fact]
    public async Task ManageIndex_GoesToOurProfilePage()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await client.GetAsync("/Identity/Account/Manage");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Profile", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task ManagePages_UseTheSitesLayout_WithoutTwoFactor()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/Identity/Account/Manage/ChangePassword");

        Assert.Contains("site-header", html);
        Assert.Contains("account-tabs", html);
        Assert.Contains("manage-menu is-active", html);   // "Manage" is highlighted in the navbar
        Assert.DoesNotContain("Two-factor", html);
    }

    // ---------- Password ----------

    [Fact]
    public async Task ChangePassword_Works_WithTheCurrentPassword()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Identity/Account/Manage/ChangePassword", new()
        {
            ["Input.OldPassword"] = TestClients.Password, ["Input.NewPassword"] = "New-pass-456", ["Input.ConfirmPassword"] = "New-pass-456"
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await PasswordIs("a@test.com", "New-pass-456"));
        Assert.Contains("Your password has been changed.", await client.GetStringAsync("/Identity/Account/Manage/ChangePassword"));
    }

    [Fact]
    public async Task ChangePassword_KeepsTheEightCharacterMinimum()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        await TestClients.PostFormAsync(client, "/Identity/Account/Manage/ChangePassword", new()
        {
            ["Input.OldPassword"] = TestClients.Password, ["Input.NewPassword"] = "Ab-1234", ["Input.ConfirmPassword"] = "Ab-1234"
        });

        Assert.True(await PasswordIs("a@test.com", TestClients.Password));   // unchanged (D-75)
    }

    // ---------- Email ----------

    [Fact]
    public async Task ChangeEmail_NeedsTheCurrentPassword()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Identity/Account/Manage/Email",
            new() { ["Input.NewEmail"] = "new@test.com", ["Input.Password"] = "Wrong-pass-1" });

        Assert.Contains("That password isn&#x27;t right.", await response.Content.ReadAsStringAsync());
        Assert.True(_factory.WithDb(db => db.Users.Any(u => u.Email == "a@test.com")));
    }

    [Fact]
    public async Task ChangeEmail_ChangesTheLoginToo()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Identity/Account/Manage/Email",
            new() { ["Input.NewEmail"] = "new@test.com", ["Input.Password"] = TestClients.Password });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = _factory.WithDb(db => db.Users.Single(u => u.FullName == "Test User"));
        Assert.Equal(("new@test.com", "new@test.com"), (user.Email, user.UserName));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Wallets")).StatusCode);   // still logged in
    }

    [Fact]
    public async Task ChangeEmail_ToAnotherAccountsEmail_IsRefused()
    {
        await TestClients.RegisterAsync(_factory, "taken@test.com");
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Identity/Account/Manage/Email",
            new() { ["Input.NewEmail"] = "taken@test.com", ["Input.Password"] = TestClients.Password });

        Assert.Contains("Another account already uses this email.", await response.Content.ReadAsStringAsync());
    }

    // ---------- Download ----------

    [Fact]
    public async Task Download_ContainsOnlyTheUsersOwnData()
    {
        var alice = await UserWithDataAsync("alice@test.com");
        await UserWithDataAsync("bob@test.com");

        var response = await TestClients.PostFormAsync(alice, "/Identity/Account/Manage/DownloadPersonalData", new(),
            tokenPage: "/Identity/Account/Manage/PersonalData");

        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Test User", json.GetProperty("Profile").GetProperty("FullName").GetString());
        Assert.Equal("alice@test.com lunch", json.GetProperty("Data").GetProperty("Transactions")[0].GetProperty("Description").GetString());
        Assert.Equal(1, json.GetProperty("Data").GetProperty("Transactions").GetArrayLength());
        Assert.Equal("Hobby", json.GetProperty("Data").GetProperty("Categories")[0].GetProperty("Name").GetString());
        Assert.DoesNotContain("bob@test.com", json.GetRawText());
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_WithAWrongPassword_DeletesNothing()
    {
        var client = await UserWithDataAsync("a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Identity/Account/Manage/DeletePersonalData",
            new() { ["Input.Password"] = "Wrong-pass-1" });

        Assert.Contains("That password isn&#x27;t right.", await response.Content.ReadAsStringAsync());
        Assert.True(_factory.WithDb(db => db.Users.Any(u => u.Email == "a@test.com")));
    }

    [Fact]
    public async Task Delete_RemovesTheUserAndAllTheirData_AndNothingElse()
    {
        var alice = await UserWithDataAsync("alice@test.com");
        await UserWithDataAsync("bob@test.com");

        var response = await TestClients.PostFormAsync(alice, "/Identity/Account/Manage/DeletePersonalData",
            new() { ["Input.Password"] = TestClients.Password });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        // Alice and everything of hers is gone (D-37)…
        Assert.False(_factory.WithDb(db => db.Users.Any(u => u.Email == "alice@test.com")));
        Assert.Equal(1, _factory.WithDb(db => db.Wallets.Count()));
        Assert.Equal(1, _factory.WithDb(db => db.Transactions.Count()));
        Assert.Equal(13, _factory.WithDb(db => db.Categories.Count()));   // 12 built-in + Bob's
        // …Bob's data is untouched…
        Assert.Equal("bob@test.com lunch", _factory.WithDb(db => db.Transactions.Single().Description));
        // …and Alice is logged out
        Assert.Contains("Know where your money goes", await alice.GetStringAsync("/"));
    }

    // ---------- Pages around logging in ----------

    [Fact]
    public async Task LockoutAndLogoutPages_ArePublic_AndInTheSitesStyle()
    {
        var client = TestClients.Anonymous(_factory);

        var lockout = await client.GetStringAsync("/Identity/Account/Lockout");
        var logout = await client.GetStringAsync("/Identity/Account/Logout");

        Assert.Contains("Account locked for a moment", lockout);
        Assert.Contains("You&#x27;re logged out", logout);
        Assert.Contains("auth-card", logout);
    }
}

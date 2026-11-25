using System.Net;

namespace PersonalFinanceManager.Tests;

// The Profile page (D-89), used through HTTP like a browser would (D-100)
public class ProfileTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static Dictionary<string, string> ProfileForm(string fullName, string workPlace = "", string bank = "") => new()
    {
        ["FullName"] = fullName,
        ["WorkPlace"] = workPlace,
        ["PreferredBank"] = bank
    };

    [Fact]
    public async Task AnonymousVisitor_IsSentToLogin()
    {
        var response = await TestClients.Anonymous(_factory).GetAsync("/Profile");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Profile_ShowsTheUsersOwnDetails()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");   // full name "Test User"

        var html = await client.GetStringAsync("/Profile");

        Assert.Contains("value=\"Test User\"", html);
        Assert.Contains("a@test.com", html);
        Assert.Contains(">TU<", html);   // initials
    }

    [Fact]
    public async Task Save_UpdatesTheDetails_AndTheNavbarName()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Profile", ProfileForm("  Maria Ivanova ", "Acme Ltd", "UniCredit"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = _factory.WithDb(db => db.Users.Single(u => u.Email == "a@test.com"));
        Assert.Equal(("Maria Ivanova", "Acme Ltd", "UniCredit"), (user.FullName, user.WorkPlace, user.PreferredBank));
        var html = await client.GetStringAsync("/Profile");
        Assert.Contains("<span class=\"user-name\">Maria</span>", html);   // the navbar greets the new first name
    }

    [Fact]
    public async Task EmptyOptionalFields_AreStoredAsEmpty()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Profile", ProfileForm("Test User", "Acme", "Bank"));

        await TestClients.PostFormAsync(client, "/Profile", ProfileForm("Test User", "   ", ""));

        var user = _factory.WithDb(db => db.Users.Single(u => u.Email == "a@test.com"));
        Assert.Null(user.WorkPlace);
        Assert.Null(user.PreferredBank);
    }

    [Fact]
    public async Task FullName_IsRequired()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Profile", ProfileForm(""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The Full name field is required.", await response.Content.ReadAsStringAsync());
        Assert.Equal("Test User", _factory.WithDb(db => db.Users.Single(u => u.Email == "a@test.com").FullName));
    }

    [Fact]
    public async Task Email_CantBeChangedThroughTheForm()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        var form = ProfileForm("Test User");
        form["Email"] = "hijack@test.com";   // added by hand (D-51)

        await TestClients.PostFormAsync(client, "/Profile", form);

        Assert.True(_factory.WithDb(db => db.Users.Any(u => u.Email == "a@test.com")));
        Assert.False(_factory.WithDb(db => db.Users.Any(u => u.Email == "hijack@test.com")));
    }

    [Fact]
    public async Task EachUser_OnlyEverSeesAndChangesTheirOwnProfile()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");

        await TestClients.PostFormAsync(bob, "/Profile", ProfileForm("Bob Builder"));
        var aliceHtml = await alice.GetStringAsync("/Profile");

        Assert.DoesNotContain("Bob", aliceHtml);
        Assert.Equal("Test User", _factory.WithDb(db => db.Users.Single(u => u.Email == "alice@test.com").FullName));
    }
}

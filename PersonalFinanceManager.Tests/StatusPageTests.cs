using System.Net;

namespace PersonalFinanceManager.Tests;

// Our own error page instead of the browser's (D-84)
public class StatusPageTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("/Profile")]              // linked from the menu, not built yet
    [InlineData("/No/Such/Page")]
    [InlineData("/Wallets/Edit/99999")]   // a record that doesn't exist
    public async Task UnknownPage_ShowsOurNotFoundPage_WithStatus404(string url)
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Page not found", html);
        Assert.Contains("site-header", html);   // inside our layout, with the navbar
        Assert.DoesNotContain("aria-current=\"page\">Dashboard", html);   // the error page isn't the Dashboard
    }

    [Fact]
    public async Task SomeoneElsesRecord_LooksExactlyLikeAMissingOne()
    {
        var alice = await TestClients.RegisterAsync(_factory, "alice@test.com");
        var bob = await TestClients.RegisterAsync(_factory, "bob@test.com");
        var aliceCash = _factory.WithDb(db => db.Wallets.Single(w => w.User.Email == "alice@test.com").Id);

        var response = await bob.GetAsync($"/Wallets/Edit/{aliceCash}");

        // Same page as for an ID that doesn't exist, so it reveals nothing (D-60)
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task FormSentToAMissingPage_StillGetsTheNotFoundPage()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await TestClients.PostFormAsync(client, "/Wallets/Edit/99999", new() { ["Name"] = "x" }, tokenPage: "/Wallets/Create");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OtherCodes_GetAGeneralMessage()
    {
        var response = await TestClients.Anonymous(_factory).GetAsync("/Home/HttpStatus?code=500");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Something went wrong", await response.Content.ReadAsStringAsync());
    }
}

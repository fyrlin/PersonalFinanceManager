namespace PersonalFinanceManager.Tests;

// The home page (D-77): visitors are invited to sign up, logged-in users are sent into the app
public class HomeTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Visitor_SeesSignUpAndLogIn()
    {
        var html = await TestClients.Anonymous(_factory).GetStringAsync("/");

        Assert.Contains("href=\"/Identity/Account/Register\"", html);
        Assert.Contains("href=\"/Identity/Account/Login\"", html);
    }

    [Fact]
    public async Task LoggedInUser_SeesLinksIntoTheApp_NotSignUpOrLogIn()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await client.GetStringAsync("/");

        Assert.Contains("href=\"/Transactions/Create\"", html);
        Assert.DoesNotContain("href=\"/Identity/Account/Register\"", html);
        Assert.DoesNotContain("href=\"/Identity/Account/Login\"", html);
    }
}

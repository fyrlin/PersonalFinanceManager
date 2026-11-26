using System.Net;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Tests;

// The demo user and sample data that Development adds at startup (D-47)
public class DemoDataTests : IDisposable
{
    private readonly TestAppFactory _factory = new() { DemoData = true };

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> LogInAsDemoAsync()
    {
        var client = TestClients.Anonymous(_factory);
        var response = await TestClients.PostFormAsync(client, "/Identity/Account/Login", new()
        {
            ["Input.Email"] = DemoDataSeeder.Email,
            ["Input.Password"] = DemoDataSeeder.Password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);   // logged in
        return client;
    }

    [Fact]
    public async Task DemoUser_CanLogIn_AndHasData()
    {
        var client = await LogInAsDemoAsync();

        var dashboard = await client.GetStringAsync("/");

        Assert.Contains("<h1>Dashboard</h1>", dashboard);
        Assert.Contains("Across 4 wallets", dashboard);
        Assert.Contains("<span class=\"user-name\">Maria</span>", dashboard);
    }

    [Fact]
    public void DemoData_CoversSevenMonths_NothingInTheFuture()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dates = _factory.WithDb(db => db.Transactions.Select(t => t.Date).ToList());

        Assert.True(dates.Count > 100);
        Assert.All(dates, d => Assert.True(d <= today));
        Assert.Equal(new DateOnly(today.Year, today.Month, 1).AddMonths(-6), dates.Min().AddDays(1 - dates.Min().Day));
        Assert.Equal(2, _factory.WithDb(db => db.Categories.Count(c => c.UserId != null)));   // Interest, Subscriptions
    }

    [Fact]
    public async Task Seeding_Again_AddsNothing()
    {
        var before = _factory.WithDb(db => (db.Users.Count(), db.Transactions.Count()));

        using (var scope = _factory.Services.CreateScope())
            await DemoDataSeeder.SeedAsync(scope.ServiceProvider);

        Assert.Equal(before, _factory.WithDb(db => (db.Users.Count(), db.Transactions.Count())));
    }

    [Fact]
    public async Task DemoUser_IsAnOrdinaryUser_OthersDontSeeTheirData()
    {
        var other = await TestClients.RegisterAsync(_factory, "a@test.com");

        var html = await other.GetStringAsync("/Transactions");

        Assert.Contains("No transactions yet", html);
        Assert.DoesNotContain("groceries", html);
    }
}

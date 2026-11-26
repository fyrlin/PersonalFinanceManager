using System.Globalization;

namespace PersonalFinanceManager.Tests;

// Changes the culture for the whole process, so it must not run at the same time as other tests
[CollectionDefinition(nameof(CultureTests), DisableParallelization = true)]
public class CultureTestsCollection;

// The app is English only (D-91): numbers, dates and amounts typed into forms use English formats
// even on a computer or in a browser set to another language
[Collection(nameof(CultureTests))]
public class CultureTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.DefaultThreadCurrentCulture ?? CultureInfo.CurrentCulture;
    private readonly TestAppFactory _factory;

    public CultureTests()
    {
        // Like a computer set to Bulgarian: 1 234,56 and a comma as the decimal separator
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("bg-BG");
        _factory = new TestAppFactory();
    }

    public void Dispose()
    {
        _factory.Dispose();
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = _previous;
    }

    [Fact]
    public async Task AmountsAreEnglish_OnABulgarianComputer_AndBrowser()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("bg-BG,de-DE;q=0.8");
        var cash = _factory.WithDb(db => db.Wallets.Single().Id);

        await TestClients.PostFormAsync(client, "/Transactions/Create", new()
        {
            ["Amount"] = "1234.56", ["Date"] = "2026-11-10", ["WalletId"] = cash.ToString(), ["CategoryId"] = "1", ["Description"] = ""
        });

        Assert.Equal(1234.56m, _factory.WithDb(db => db.Transactions.Single().Amount));
        Assert.Contains("1,234.56 €", await client.GetStringAsync("/Wallets"));
    }
}

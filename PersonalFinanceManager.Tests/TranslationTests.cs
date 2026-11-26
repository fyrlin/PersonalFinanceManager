using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PersonalFinanceManager.Tests;

// The Bulgarian translation (D-91): complete, and actually used by the pages
public partial class TranslationTests : IDisposable
{
    private readonly TestAppFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    // ---------- The translation file is complete ----------

    // The Web project's folder, found from where the tests run (…/PersonalFinanceManager.Tests/bin/Debug/net10.0)
    private static string WebFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "PersonalFinanceManager.Web")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "PersonalFinanceManager.Web");
    }

    private const string Text = @"""((?:[^""\\]|\\.)*)""";

    // Every way an English text reaches the translator in this app's code
    [GeneratedRegex(@"\bL\[\s*" + Text + "|_localizer\\[\\s*" + Text + "|ErrorMessage\\s*=\\s*" + Text + "|Display\\(Name\\s*=\\s*" + Text +
                    "|TempData\\[\"Message\"\\]\\s*=\\s*" + Text + "|StatusMessage\\s*=\\s*" + Text +
                    "|\\bL\\.Count\\([^,]+,\\s*" + Text + "\\s*,\\s*" + Text + "|\\bL\\[\\s*[^\\]\"]*\\?\\s*" + Text + "\\s*:\\s*" + Text)]
    private static partial Regex TranslatedText();

    // Razor (@* *@) and C# (//) comments aren't shown to anyone
    [GeneratedRegex(@"@\*(?s:.*?)\*@|^\s*//[^\n]*", RegexOptions.Multiline)]
    private static partial Regex Comments();

    [Fact]
    public void EveryTextInTheCode_HasABulgarianTranslation()
    {
        var web = WebFolder();
        var translated = XDocument.Load(Path.Combine(web, "Resources", "SharedResource.bg.resx"))
            .Root!.Elements("data").ToDictionary(d => (string)d.Attribute("name")!, d => (string)d.Element("value")!);

        var used = new HashSet<string>();
        foreach (var file in Directory.EnumerateFiles(web, "*.*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".cs") || f.EndsWith(".cshtml")) && !f.Contains("/bin/") && !f.Contains("/obj/")))
        {
            var code = Comments().Replace(File.ReadAllText(file), "");
            foreach (Match m in TranslatedText().Matches(code))
                foreach (Group g in m.Groups.Values.Skip(1).Where(g => g.Success))
                    used.Add(Regex.Unescape(g.Value));
        }

        // Shown through variables: wallet types, income/expense, built-in categories (D-33), "Everything else" (D-85)
        used.UnionWith(["Cash", "Bank", "Savings", "Card", "Income", "Expense", "Salary", "Freelance", "Gifts", "Other income",
            "Food", "Rent", "Utilities", "Transport", "Health", "Entertainment", "Shopping", "Other", "Everything else"]);

        var missing = used.Where(t => !translated.ContainsKey(t)).Order().ToList();
        Assert.True(missing.Count == 0, "Missing in SharedResource.bg.resx:\n" + string.Join("\n", missing));
        Assert.True(used.Count > 250);   // the search really found the app's texts
        Assert.All(translated, t => Assert.False(string.IsNullOrWhiteSpace(t.Value), $"Empty translation for \"{t.Key}\""));
    }

    // ---------- The pages use it ----------

    private static Task<HttpResponseMessage> SwitchToBulgarianAsync(HttpClient client) =>
        TestClients.PostFormAsync(client, "/Language/Set", new() { ["culture"] = "bg", ["returnUrl"] = "/Wallets" }, tokenPage: "/");

    [Fact]
    public void English_IsTheDefault()
    {
        var html = TestClients.Anonymous(_factory).GetStringAsync("/").Result;

        Assert.Contains("<html lang=\"en\" data-decimal-separator=\".\">", html);
        Assert.Contains("Know where your money goes", html);
    }

    [Fact]
    public async Task LanguageSwitch_RemembersBulgarian_AndReturnsToTheSamePage()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var response = await SwitchToBulgarianAsync(client);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Wallets", response.Headers.Location!.OriginalString);
        var html = await client.GetStringAsync("/Wallets");
        Assert.Contains("<html lang=\"bg\" data-decimal-separator=\",\">", html);
        Assert.Contains("<h1>Портфейли</h1>", html);
        Assert.Contains("aria-pressed=\"true\" lang=\"bg\"", html);
    }

    [Fact]
    public async Task LanguageSwitch_NeverSendsYouToAnotherSite()
    {
        var client = TestClients.Anonymous(_factory);

        var response = await TestClients.PostFormAsync(client, "/Language/Set",
            new() { ["culture"] = "bg", ["returnUrl"] = "https://evil.example.com/" }, tokenPage: "/");

        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task InBulgarian_BuiltInsAreTranslated_OwnNamesStayAsTyped()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await TestClients.PostFormAsync(client, "/Categories/Create", new() { ["Name"] = "Pets", ["Type"] = "1", ["Icon"] = "heart" });
        await SwitchToBulgarianAsync(client);

        var html = await client.GetStringAsync("/Categories");

        Assert.Contains(">Храна<", html);      // built-in Food
        Assert.Contains(">Pets<", html);       // the user's own
        Assert.Contains(">Вградена<", html);   // the Built-in badge
    }

    [Fact]
    public async Task InBulgarian_AmountsUseADecimalComma_InAndOut()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await SwitchToBulgarianAsync(client);
        var cash = _factory.WithDb(db => db.Wallets.Single().Id);

        // Typed the Bulgarian way: comma for decimals
        var response = await TestClients.PostFormAsync(client, "/Transactions/Create", new()
        {
            ["Amount"] = "1234,56", ["Date"] = "2026-11-10", ["WalletId"] = cash.ToString(), ["CategoryId"] = "1", ["Description"] = "Заплата"
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(1234.56m, _factory.WithDb(db => db.Transactions.Single().Amount));
        var html = await client.GetStringAsync("/Wallets");
        // Bulgarian format: a (non-breaking) space between thousands, a comma for decimals; the HTML may write the space as &#xA0;
        Assert.Contains("1\u00A0234,56 €", System.Net.WebUtility.HtmlDecode(html));
    }

    [Fact]
    public async Task InBulgarian_ValidationMessagesAreTranslated()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await SwitchToBulgarianAsync(client);

        var response = await TestClients.PostFormAsync(client, "/Wallets/Create",
            new() { ["Name"] = "", ["Type"] = "0", ["InitialBalance"] = "0" });

        Assert.Contains("Полето „Име“ е задължително.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SignUpInBulgarian_NamesTheDefaultWalletInBulgarian()
    {
        var client = TestClients.Anonymous(_factory);
        await TestClients.PostFormAsync(client, "/Language/Set", new() { ["culture"] = "bg", ["returnUrl"] = "/" }, tokenPage: "/");

        await TestClients.PostFormAsync(client, "/Identity/Account/Register", new()
        {
            ["Input.FullName"] = "Мария Иванова", ["Input.Email"] = "maria@test.com",
            ["Input.Password"] = TestClients.Password, ["Input.ConfirmPassword"] = TestClients.Password
        });

        Assert.Equal("В брой", _factory.WithDb(db => db.Wallets.Single().Name));
    }

    [Fact]
    public async Task InBulgarian_ACategoryCantCopyABuiltInsTranslatedName()
    {
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");
        await SwitchToBulgarianAsync(client);

        // "храна" is how a Bulgarian user sees the built-in Food (D-91)
        var response = await TestClients.PostFormAsync(client, "/Categories/Create", new() { ["Name"] = "храна", ["Type"] = "1", ["Icon"] = "tag" });

        Assert.Contains("Вече има разходна категория „храна“.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OneEnglishWord_TwoBulgarianWords()
    {
        // "Income" is "Приход" as a transaction type, "Приходи" as a total (SharedResource.resx, D-91)
        var client = await TestClients.RegisterAsync(_factory, "a@test.com");

        var english = await client.GetStringAsync("/Reports");
        await SwitchToBulgarianAsync(client);
        var bulgarian = await client.GetStringAsync("/Reports");
        var filter = await client.GetStringAsync("/Transactions");

        Assert.Contains("<span class=\"eyebrow\">Income</span>", english);
        Assert.Contains("<span class=\"eyebrow\">Приходи</span>", bulgarian);
        Assert.Contains("<span>Приход</span>", filter);
    }
}

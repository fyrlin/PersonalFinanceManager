using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PersonalFinanceManager.Tests;

// Browser-like clients for the test app: they keep cookies, and don't follow redirects,
// so tests can check where a request redirects to
public static partial class TestClients
{
    public const string Password = "Test-pass-123";

    public static HttpClient Anonymous(TestAppFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

    // Signs up through the real Sign up page; the client is then logged in as that user
    public static async Task<HttpClient> RegisterAsync(TestAppFactory factory, string email)
    {
        var client = Anonymous(factory);

        var response = await PostFormAsync(client, "/Identity/Account/Register", new()
        {
            ["Input.FullName"] = "Test User",
            ["Input.Email"] = email,
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        return client;
    }

    // Submits a form the way a browser does: first opens a page with a form to get
    // its anti-forgery token (D-61), then posts the fields together with the token.
    // tokenPage: where to get the token, if the form's own address can't be opened with GET
    public static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string url, Dictionary<string, string> fields, string? tokenPage = null)
    {
        var page = await client.GetStringAsync(tokenPage ?? url);
        fields["__RequestVerificationToken"] = TokenRegex().Match(page).Groups[1].Value;

        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)"[^>]*>""")]
    private static partial Regex TokenRegex();
}

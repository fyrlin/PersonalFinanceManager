using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.WebEncoders;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews(o =>
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddRazorPages();

// Razor writes letters of every alphabet as they are (€, −, Cyrillic) instead of as &#x…; codes.
// <, >, & and quotes are still encoded, so XSS protection is unchanged (D-63)
builder.Services.Configure<WebEncoderOptions>(o =>
    o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));

// Deleting and exporting a user's data (D-37, D-90)
builder.Services.AddScoped<UserDataService>();

builder.Services.AddDefaultIdentity<ApplicationUser>(o =>
    {
        o.SignIn.RequireConfirmedAccount = false;
        // At least 8 characters; Identity's uppercase/lowercase/digit/symbol rules stay on (D-75)
        o.Password.RequiredLength = 8;
    })
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();

    // A demo user with sample data, for presenting (D-47); switched on in appsettings.Development.json
    if (app.Configuration.GetValue<bool>("DemoData:Enabled"))
        await DemoDataSeeder.SeedAsync(scope.ServiceProvider);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// An empty error response (e.g. 404 for an unknown address or someone else's record) is
// replaced by our own page, HomeController.HttpStatus; the browser keeps the address it asked for (D-84)
app.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}");

app.UseHttpsRedirection();

// The app is English only (D-91): numbers, dates and amounts typed into forms always use English
// formats (1,234.56, 21 Oct 2026), whatever language the server or the browser is set to
var english = new RequestLocalizationOptions().SetDefaultCulture("en").AddSupportedCultures("en").AddSupportedUICultures("en");
english.RequestCultureProviders.Clear();
app.UseRequestLocalization(english);

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Static files (CSS, JS, fonts, images) are endpoints too, so the fallback policy would
// put them behind login; they must load on public pages (D-62)
app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapRazorPages();

app.Run();

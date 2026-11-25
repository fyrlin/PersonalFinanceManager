using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Tests;

// Starts the real web app in memory, with a fresh SQLite database that lives only in memory (D-100)
public class TestAppFactory : WebApplicationFactory<Program>
{
    // An in-memory SQLite database exists only while a connection to it is open,
    // so one connection stays open for the factory's whole life
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    // Whether Program.cs adds the demo user and data at startup
    public bool DemoData { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        // Development: Program.cs then applies the migrations to the new database (D-46)
        builder.UseEnvironment("Development");

        // Tests start from an empty database, without the demo user (D-47); DemoDataTests switch it back on
        builder.UseSetting("DemoData:Enabled", DemoData ? "true" : "false");

        builder.ConfigureServices(services =>
        {
            // Replace the finance.db registration from Program.cs with the in-memory database
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    // Direct database access, to set up data or check what a request changed
    public T WithDb<T>(Func<AppDbContext, T> action)
    {
        using var scope = Services.CreateScope();
        return action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}

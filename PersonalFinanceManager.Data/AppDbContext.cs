using Microsoft.EntityFrameworkCore;

namespace PersonalFinanceManager.Data;

public class AppDbContext : DbContext
{
    public DbSet<Account> Account { get; set; }
    public DbSet<Category> Category { get; set; }
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
        
    }

}
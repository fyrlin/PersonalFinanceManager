using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace PersonalFinanceManager.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Wallet> Wallets { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<Transaction> Transactions { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Must run first: configures the AspNet* Identity tables (D-21)
        base.OnModelCreating(builder);

        // A user's wallets and custom categories belong to them (D-30, D-32, D-37)
        builder.Entity<Wallet>()
            .HasOne(w => w.User)
            .WithMany()
            .HasForeignKey(w => w.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Category>()
            .HasOne(c => c.User)
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Block deleting a wallet or category that still has transactions (D-37)
        builder.Entity<Transaction>()
            .HasOne(t => t.Wallet)
            .WithMany(w => w.Transactions)
            .HasForeignKey(t => t.WalletId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Transaction>()
            .HasOne(t => t.Category)
            .WithMany(c => c.Transactions)
            .HasForeignKey(t => t.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Reports filter by date range (D-34)
        builder.Entity<Transaction>()
            .HasIndex(t => t.Date);

        // One user can't have two categories with the same name and type (D-32)
        builder.Entity<Category>()
            .HasIndex(c => new { c.UserId, c.Name, c.Type })
            .IsUnique();

        // Built-in categories: UserId = null, fixed IDs required by HasData (D-33); icons from the design (D-82)
        builder.Entity<Category>().HasData(
            new Category { Id = 1, Name = "Salary", Type = TransactionType.Income, Icon = "briefcase" },
            new Category { Id = 2, Name = "Freelance", Type = TransactionType.Income, Icon = "laptop" },
            new Category { Id = 3, Name = "Gifts", Type = TransactionType.Income, Icon = "gift" },
            new Category { Id = 4, Name = "Other income", Type = TransactionType.Income, Icon = "coins" },
            new Category { Id = 5, Name = "Food", Type = TransactionType.Expense, Icon = "apple" },
            new Category { Id = 6, Name = "Rent", Type = TransactionType.Expense, Icon = "house" },
            new Category { Id = 7, Name = "Utilities", Type = TransactionType.Expense, Icon = "bolt" },
            new Category { Id = 8, Name = "Transport", Type = TransactionType.Expense, Icon = "bus" },
            new Category { Id = 9, Name = "Health", Type = TransactionType.Expense, Icon = "heart" },
            new Category { Id = 10, Name = "Entertainment", Type = TransactionType.Expense, Icon = "ticket" },
            new Category { Id = 11, Name = "Shopping", Type = TransactionType.Expense, Icon = "bag" },
            new Category { Id = 12, Name = "Other", Type = TransactionType.Expense, Icon = "tag" }
        );
    }
}

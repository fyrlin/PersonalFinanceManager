using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinanceManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWalletCreatedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Wallets",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            // Added by hand (D-88): wallets that already exist get a real date instead of year 1:
            // when their owner registered, or the date of their first transaction if that is earlier
            migrationBuilder.Sql(
                """
                UPDATE Wallets SET CreatedAt = (SELECT u.CreatedAt FROM AspNetUsers u WHERE u.Id = Wallets.UserId);
                UPDATE Wallets SET CreatedAt = (SELECT MIN(t.Date) FROM Transactions t WHERE t.WalletId = Wallets.Id) || ' 00:00:00'
                WHERE EXISTS (SELECT 1 FROM Transactions t WHERE t.WalletId = Wallets.Id AND t.Date < substr(Wallets.CreatedAt, 1, 10));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Wallets");
        }
    }
}

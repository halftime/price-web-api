using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace price_web_api.Migrations
{
    /// <inheritdoc />
    public partial class CurrencyAndFxRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing prices are intentionally discarded when introducing currencies.
            // Investment definitions are retained; this runs only once on upgrade.
            migrationBuilder.Sql("DELETE FROM PriceRecords;");

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "PriceRecords",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "USD");

            migrationBuilder.CreateTable(
                name: "FxRecords",
                columns: table => new
                {
                    baseCurrency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    quoteCurrency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    rate = table.Column<decimal>(type: "decimal(18,8)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FxRecords", x => new { x.baseCurrency, x.quoteCurrency, x.date });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FxRecords");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "PriceRecords");
        }
    }
}

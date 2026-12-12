using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PocketAdvisor.DbContexts.Migrations;

/// <inheritdoc />
public partial class AddExchangeRates
    : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ExchangeRates",
            columns: table => new
            {
                Base = table.Column<int>(type: "integer", nullable: false),
                Target = table.Column<int>(type: "integer", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Rate = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExchangeRates", x => new { x.Base, x.Target, x.Date });
            }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ExchangeRates"
        );
    }
}

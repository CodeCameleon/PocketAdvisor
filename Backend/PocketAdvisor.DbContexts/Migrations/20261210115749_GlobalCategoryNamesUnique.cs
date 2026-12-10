using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PocketAdvisor.DbContexts.Migrations;

/// <inheritdoc />
public partial class GlobalCategoryNamesUnique
    : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Categories_Name_UserId",
            table: "Categories"
        );

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Name_UserId",
            table: "Categories",
            columns: new[] { "Name", "UserId" },
            unique: true
        ).Annotation("Npgsql:NullsDistinct", false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Categories_Name_UserId",
            table: "Categories"
        );

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Name_UserId",
            table: "Categories",
            columns: new[] { "Name", "UserId" },
            unique: true
        );
    }
}

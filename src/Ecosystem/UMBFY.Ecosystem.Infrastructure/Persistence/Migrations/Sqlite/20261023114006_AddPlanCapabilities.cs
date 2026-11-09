using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class AddPlanCapabilities : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CapabilitiesJson",
            table: "ProductPlans",
            type: "TEXT",
            maxLength: 8000,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CapabilitiesJson",
            table: "ProductPlans");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class AddFreePlanAllowances : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AllowancesJson",
            table: "ProductPlans",
            type: "TEXT",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "AllowanceUses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                InstallationId = table.Column<Guid>(type: "TEXT", nullable: false),
                Domain = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true),
                PackageId = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                AllowanceKey = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Reference = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AllowanceUses", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AllowanceUses_InstallationId_PackageId_AllowanceKey_Reference",
            table: "AllowanceUses",
            columns: new[] { "InstallationId", "PackageId", "AllowanceKey", "Reference" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AllowanceUses_OrganizationId_PackageId_AllowanceKey_Domain",
            table: "AllowanceUses",
            columns: new[] { "OrganizationId", "PackageId", "AllowanceKey", "Domain" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AllowanceUses");

        migrationBuilder.DropColumn(
            name: "AllowancesJson",
            table: "ProductPlans");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class AddIssuedLicenceKeys : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IssuedLicenceKeys",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                LicenceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                PlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                CustomerName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                DomainsJson = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                NonProductionHostsJson = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                CapabilitiesJson = table.Column<string>(type: "TEXT", maxLength: 8000, nullable: false),
                KeyId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                IssuedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                IssuedByOperatorId = table.Column<Guid>(type: "TEXT", nullable: true),
                IssuedByEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: true),
                LicenceKey = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IssuedLicenceKeys", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IssuedLicenceKeys_IssuedUtc",
            table: "IssuedLicenceKeys",
            column: "IssuedUtc");

        migrationBuilder.CreateIndex(
            name: "IX_IssuedLicenceKeys_LicenceId",
            table: "IssuedLicenceKeys",
            column: "LicenceId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_IssuedLicenceKeys_ProductId",
            table: "IssuedLicenceKeys",
            column: "ProductId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "IssuedLicenceKeys");
    }
}

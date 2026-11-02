using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class AddAdminCommerceCatalogManagement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "SortOrder",
            table: "Products",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "FeaturesJson",
            table: "ProductPlans",
            type: "TEXT",
            maxLength: 8000,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "RequiresManualProvisioning",
            table: "ProductPlans",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "Status",
            table: "ProductPlans",
            type: "TEXT",
            maxLength: 32,
            nullable: false,
            defaultValue: "Draft");

        migrationBuilder.Sql(
            """
            UPDATE "ProductPlans"
            SET "Status" = CASE WHEN "IsActive" = 1 THEN 'Active' ELSE 'Draft' END;
            """);

        migrationBuilder.CreateTable(
            name: "PaymentProviderCatalogMappings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Provider = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ProviderMode = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: true),
                PriceId = table.Column<Guid>(type: "TEXT", nullable: true),
                ProviderProductReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                ProviderPriceReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                IdempotencyKey = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                SyncStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                LastSyncError = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: true),
                LastSyncedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentProviderCatalogMappings", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PaymentProviderCatalogMappings_IdempotencyKey",
            table: "PaymentProviderCatalogMappings",
            column: "IdempotencyKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PaymentProviderCatalogMappings_Provider_ProviderMode_PriceId",
            table: "PaymentProviderCatalogMappings",
            columns: new[] { "Provider", "ProviderMode", "PriceId" });

        migrationBuilder.CreateIndex(
            name: "IX_PaymentProviderCatalogMappings_Provider_ProviderMode_ProductId",
            table: "PaymentProviderCatalogMappings",
            columns: new[] { "Provider", "ProviderMode", "ProductId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PaymentProviderCatalogMappings");

        migrationBuilder.DropColumn(
            name: "SortOrder",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "FeaturesJson",
            table: "ProductPlans");

        migrationBuilder.DropColumn(
            name: "RequiresManualProvisioning",
            table: "ProductPlans");

        migrationBuilder.DropColumn(
            name: "Status",
            table: "ProductPlans");
    }
}

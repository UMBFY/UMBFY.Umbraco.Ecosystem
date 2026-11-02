using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class AddCommercialCatalogAndBilling : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
            migrationBuilder.DropIndex(
                name: "IX_Entitlements_OrganizationId_FeatureKey",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "FeatureKey",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "Quantity",
                table: "Entitlements");

            migrationBuilder.RenameColumn(
                name: "ValidToUtc",
                table: "Entitlements",
                newName: "ValidUntilUtc");

            migrationBuilder.RenameColumn(
                name: "LicenseId",
                table: "Entitlements",
                newName: "PlanId");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Products",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DocumentationUrl",
                table: "Products",
                type: "TEXT",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IconUrl",
                table: "Products",
                type: "TEXT",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PackageId",
                table: "Products",
                type: "TEXT",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Products",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "EntitlementId",
                table: "Licenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "GraceUntilUtc",
                table: "Licenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InstallationId",
                table: "Licenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PackageId",
                table: "Licenses",
                type: "TEXT",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PlanId",
                table: "Licenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InstallationLimit",
                table: "Entitlements",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "ProductId",
                table: "Entitlements",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "SourceId",
                table: "Entitlements",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "SourceType",
                table: "Entitlements",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Entitlements",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "CheckoutSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PriceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ProviderSessionReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    CheckoutUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    ClientReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ExpiresUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CompletedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckoutSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CommercialOutboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    AggregateId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ProcessedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    AvailableUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialOutboxMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EntitlementAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EntitlementId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InstallationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AssignedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntitlementAssignments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OrgSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PriceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ProviderCustomerReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    ProviderSubscriptionReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    ProviderCheckoutSessionReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    StartedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CurrentPeriodStartUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CurrentPeriodEndUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CancelRequestedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    EffectiveEndUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CanceledUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    TrialEndsUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrgSubscriptions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcessedPaymentEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ProviderEventId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    EventType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    PayloadHash = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    ProcessedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessedPaymentEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    BillingType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    BillingInterval = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    TrialDays = table.Column<int>(type: "INTEGER", nullable: false),
                    InstallationLimit = table.Column<int>(type: "INTEGER", nullable: false),
                    EntitlementType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductPlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    AmountMinor = table.Column<long>(type: "INTEGER", nullable: false),
                    BillingInterval = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ProviderPriceReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    EffectiveUntilUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductPrices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Purchases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PriceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    PurchasedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ProviderReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Purchases", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Products_Code",
                table: "Products",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Licenses_EntitlementId_InstallationId",
                table: "Licenses",
                columns: new[] { "EntitlementId", "InstallationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entitlements_OrganizationId_ProductId",
                table: "Entitlements",
                columns: new[] { "OrganizationId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_Entitlements_OrganizationId_SourceType_SourceId",
                table: "Entitlements",
                columns: new[] { "OrganizationId", "SourceType", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CheckoutSessions_OrganizationId",
                table: "CheckoutSessions",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoutSessions_ProviderSessionReference",
                table: "CheckoutSessions",
                column: "ProviderSessionReference");

            migrationBuilder.CreateIndex(
                name: "IX_CommercialOutboxMessages_Status_AvailableUtc",
                table: "CommercialOutboxMessages",
                columns: new[] { "Status", "AvailableUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EntitlementAssignments_EntitlementId_InstallationId",
                table: "EntitlementAssignments",
                columns: new[] { "EntitlementId", "InstallationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntitlementAssignments_OrganizationId",
                table: "EntitlementAssignments",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrgSubscriptions_OrganizationId",
                table: "OrgSubscriptions",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrgSubscriptions_ProviderSubscriptionReference",
                table: "OrgSubscriptions",
                column: "ProviderSubscriptionReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedPaymentEvents_Provider_ProviderEventId",
                table: "ProcessedPaymentEvents",
                columns: new[] { "Provider", "ProviderEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductPlans_ProductId",
                table: "ProductPlans",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPlans_ProductId_Code",
                table: "ProductPlans",
                columns: new[] { "ProductId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_PlanId",
                table: "ProductPrices",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_OrganizationId",
                table: "Purchases",
                column: "OrganizationId");
        }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
            migrationBuilder.DropTable(
                name: "CheckoutSessions");

            migrationBuilder.DropTable(
                name: "CommercialOutboxMessages");

            migrationBuilder.DropTable(
                name: "EntitlementAssignments");

            migrationBuilder.DropTable(
                name: "OrgSubscriptions");

            migrationBuilder.DropTable(
                name: "ProcessedPaymentEvents");

            migrationBuilder.DropTable(
                name: "ProductPlans");

            migrationBuilder.DropTable(
                name: "ProductPrices");

            migrationBuilder.DropTable(
                name: "Purchases");

            migrationBuilder.DropIndex(
                name: "IX_Products_Code",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Licenses_EntitlementId_InstallationId",
                table: "Licenses");

            migrationBuilder.DropIndex(
                name: "IX_Entitlements_OrganizationId_ProductId",
                table: "Entitlements");

            migrationBuilder.DropIndex(
                name: "IX_Entitlements_OrganizationId_SourceType_SourceId",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DocumentationUrl",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "IconUrl",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PackageId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "EntitlementId",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "GraceUntilUtc",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "InstallationId",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "PackageId",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "PlanId",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "InstallationLimit",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "ProductId",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "SourceId",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "SourceType",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Entitlements");

            migrationBuilder.RenameColumn(
                name: "ValidUntilUtc",
                table: "Entitlements",
                newName: "ValidToUtc");

            migrationBuilder.RenameColumn(
                name: "PlanId",
                table: "Entitlements",
                newName: "LicenseId");

            migrationBuilder.AddColumn<string>(
                name: "FeatureKey",
                table: "Entitlements",
                type: "TEXT",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Quantity",
                table: "Entitlements",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entitlements_OrganizationId_FeatureKey",
                table: "Entitlements",
                columns: new[] { "OrganizationId", "FeatureKey" });
    }
}

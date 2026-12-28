using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.SqlServer;
/// <inheritdoc />
public partial class AddPlanBundles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ParentEntitlementId",
            table: "Entitlements",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PlanBundleItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BundlePlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IncludedPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanBundleItems", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Entitlements_ParentEntitlementId",
            table: "Entitlements",
            column: "ParentEntitlementId");

        migrationBuilder.CreateIndex(
            name: "IX_PlanBundleItems_BundlePlanId_IncludedPlanId",
            table: "PlanBundleItems",
            columns: new[] { "BundlePlanId", "IncludedPlanId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlanBundleItems_IncludedPlanId",
            table: "PlanBundleItems",
            column: "IncludedPlanId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlanBundleItems");

        migrationBuilder.DropIndex(
            name: "IX_Entitlements_ParentEntitlementId",
            table: "Entitlements");

        migrationBuilder.DropColumn(
            name: "ParentEntitlementId",
            table: "Entitlements");
    }
}

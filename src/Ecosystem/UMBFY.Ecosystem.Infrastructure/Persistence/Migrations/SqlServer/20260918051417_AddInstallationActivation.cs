using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.SqlServer;

/// <inheritdoc />
public partial class AddInstallationActivation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InstallationActivationRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CodeHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ConsumedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                Domain = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: true),
                Environment = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                UmbracoVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                HubVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Nonce = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstallationActivationRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_InstallationActivationRequests_Installations_InstallationId",
                    column: x => x.InstallationId,
                    principalTable: "Installations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_InstallationActivationRequests_CodeHash",
            table: "InstallationActivationRequests",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InstallationActivationRequests_InstallationId_Status",
            table: "InstallationActivationRequests",
            columns: new[] { "InstallationId", "Status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InstallationActivationRequests");
    }
}

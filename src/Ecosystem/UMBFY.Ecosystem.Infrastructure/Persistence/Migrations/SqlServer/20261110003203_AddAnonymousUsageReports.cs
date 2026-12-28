using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.SqlServer;

/// <inheritdoc />
public partial class AddAnonymousUsageReports : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AnonymousUsageReports",
            columns: table => new
            {
                AnonymousId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UmbracoVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                HubVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Environment = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                PackagesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                FirstSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReportCount = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnonymousUsageReports", x => x.AnonymousId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AnonymousUsageReports_LastSeenUtc",
            table: "AnonymousUsageReports",
            column: "LastSeenUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AnonymousUsageReports");
    }
}

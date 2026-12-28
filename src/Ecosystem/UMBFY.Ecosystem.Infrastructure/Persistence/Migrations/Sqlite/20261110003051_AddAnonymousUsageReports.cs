using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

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
                AnonymousId = table.Column<Guid>(type: "TEXT", nullable: false),
                UmbracoVersion = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                HubVersion = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                Environment = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                PackagesJson = table.Column<string>(type: "TEXT", maxLength: 8000, nullable: false),
                FirstSeenUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                LastSeenUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ReportCount = table.Column<int>(type: "INTEGER", nullable: false)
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

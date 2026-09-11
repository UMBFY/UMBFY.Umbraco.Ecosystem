using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPackageReleasesAndUpdateTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FirstSeenUtc",
                table: "InstallationPackages",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "LastReportedHubVersion",
                table: "InstallationPackages",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastReportedUmbracoVersion",
                table: "InstallationPackages",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSeenUtc",
                table: "InstallationPackages",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<int>(
                name: "ReportingStatus",
                table: "InstallationPackages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "PackageChannelPreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InstallationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PreferredChannel = table.Column<int>(type: "INTEGER", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackageChannelPreferences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PackageReleases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PackageId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Version = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Channel = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    SupportStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ReleasedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    SupportedUmbracoRange = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    MinimumHubVersion = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    ChangesMarkdown = table.Column<string>(type: "TEXT", nullable: true),
                    FixesMarkdown = table.Column<string>(type: "TEXT", nullable: true),
                    BreakingChangesMarkdown = table.Column<string>(type: "TEXT", nullable: true),
                    UpgradeNotesMarkdown = table.Column<string>(type: "TEXT", nullable: true),
                    ChangelogUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    PackageDownloadUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    NugetPackageId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    IsSecurityUpdate = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsCritical = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsBreakingChange = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    PublishedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackageReleases", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PackageUpdateNotificationStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InstallationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PackageId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    TargetVersion = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    FirstSeenUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastSeenUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    DismissedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    AcknowledgedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackageUpdateNotificationStates", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PackageChannelPreferences_OrganizationId_InstallationId",
                table: "PackageChannelPreferences",
                columns: new[] { "OrganizationId", "InstallationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PackageReleases_PackageId_Status_Channel",
                table: "PackageReleases",
                columns: new[] { "PackageId", "Status", "Channel" });

            migrationBuilder.CreateIndex(
                name: "IX_PackageReleases_PackageId_Version",
                table: "PackageReleases",
                columns: new[] { "PackageId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PackageUpdateNotificationStates_InstallationId_PackageId_TargetVersion",
                table: "PackageUpdateNotificationStates",
                columns: new[] { "InstallationId", "PackageId", "TargetVersion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PackageChannelPreferences");

            migrationBuilder.DropTable(
                name: "PackageReleases");

            migrationBuilder.DropTable(
                name: "PackageUpdateNotificationStates");

            migrationBuilder.DropColumn(
                name: "FirstSeenUtc",
                table: "InstallationPackages");

            migrationBuilder.DropColumn(
                name: "LastReportedHubVersion",
                table: "InstallationPackages");

            migrationBuilder.DropColumn(
                name: "LastReportedUmbracoVersion",
                table: "InstallationPackages");

            migrationBuilder.DropColumn(
                name: "LastSeenUtc",
                table: "InstallationPackages");

            migrationBuilder.DropColumn(
                name: "ReportingStatus",
                table: "InstallationPackages");
        }
    }
}

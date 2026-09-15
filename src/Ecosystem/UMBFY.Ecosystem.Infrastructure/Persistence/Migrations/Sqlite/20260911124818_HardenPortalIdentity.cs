using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class HardenPortalIdentity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "EmailVerifiedUtc",
            table: "PortalUsers",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "FailedLoginCount",
            table: "PortalUsers",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LockoutEndUtc",
            table: "PortalUsers",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "PasswordChangedUtc",
            table: "PortalUsers",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SecurityStamp",
            table: "PortalUsers",
            type: "TEXT",
            maxLength: 64,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "PortalAuthSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                RefreshTokenHash = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                SecurityStamp = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                RevokedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                LastSeenUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                UserAgent = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                IpAddress = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PortalAuthSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_PortalAuthSessions_PortalUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "PortalUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PortalSecurityTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                Purpose = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                TokenHash = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ConsumedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PortalSecurityTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_PortalSecurityTokens_PortalUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "PortalUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PortalAuthSessions_RefreshTokenHash",
            table: "PortalAuthSessions",
            column: "RefreshTokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PortalAuthSessions_UserId",
            table: "PortalAuthSessions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_PortalSecurityTokens_UserId_Purpose_TokenHash",
            table: "PortalSecurityTokens",
            columns: new[] { "UserId", "Purpose", "TokenHash" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PortalAuthSessions");

        migrationBuilder.DropTable(
            name: "PortalSecurityTokens");

        migrationBuilder.DropColumn(
            name: "EmailVerifiedUtc",
            table: "PortalUsers");

        migrationBuilder.DropColumn(
            name: "FailedLoginCount",
            table: "PortalUsers");

        migrationBuilder.DropColumn(
            name: "LockoutEndUtc",
            table: "PortalUsers");

        migrationBuilder.DropColumn(
            name: "PasswordChangedUtc",
            table: "PortalUsers");

        migrationBuilder.DropColumn(
            name: "SecurityStamp",
            table: "PortalUsers");
    }
}

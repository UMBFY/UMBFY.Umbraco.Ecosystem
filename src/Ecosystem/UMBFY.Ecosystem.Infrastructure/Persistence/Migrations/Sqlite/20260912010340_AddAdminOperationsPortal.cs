using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class AddAdminOperationsPortal : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "AssignedOperatorId",
            table: "SupportSubmissions",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AssignedUtc",
            table: "SupportSubmissions",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "AdminAuditEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TimestampUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                OperatorId = table.Column<Guid>(type: "TEXT", nullable: true),
                OperatorEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: true),
                Action = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                TargetType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                TargetId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                Outcome = table.Column<int>(type: "INTEGER", nullable: false),
                Reason = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                CorrelationId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                DetailJson = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AdminAuditEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InternalNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TargetType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                TargetId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                AuthorOperatorId = table.Column<Guid>(type: "TEXT", nullable: false),
                AuthorEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                Body = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InternalNotes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UmbfyOperators",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Email = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                PasswordSalt = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Role = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                SecurityStamp = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                FailedLoginCount = table.Column<int>(type: "INTEGER", nullable: false),
                LockoutEndUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                LastLoginUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UmbfyOperators", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OperatorAuthSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OperatorId = table.Column<Guid>(type: "TEXT", nullable: false),
                RefreshTokenHash = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                RevokedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                CreatedIp = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                UserAgent = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OperatorAuthSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_OperatorAuthSessions_UmbfyOperators_OperatorId",
                    column: x => x.OperatorId,
                    principalTable: "UmbfyOperators",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SupportSubmissions_AssignedOperatorId",
            table: "SupportSubmissions",
            column: "AssignedOperatorId");

        migrationBuilder.CreateIndex(
            name: "IX_AdminAuditEvents_Action_TimestampUtc",
            table: "AdminAuditEvents",
            columns: new[] { "Action", "TimestampUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AdminAuditEvents_TargetType_TargetId",
            table: "AdminAuditEvents",
            columns: new[] { "TargetType", "TargetId" });

        migrationBuilder.CreateIndex(
            name: "IX_AdminAuditEvents_TimestampUtc",
            table: "AdminAuditEvents",
            column: "TimestampUtc");

        migrationBuilder.CreateIndex(
            name: "IX_InternalNotes_TargetType_TargetId_CreatedUtc",
            table: "InternalNotes",
            columns: new[] { "TargetType", "TargetId", "CreatedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_OperatorAuthSessions_OperatorId",
            table: "OperatorAuthSessions",
            column: "OperatorId");

        migrationBuilder.CreateIndex(
            name: "IX_OperatorAuthSessions_RefreshTokenHash",
            table: "OperatorAuthSessions",
            column: "RefreshTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_UmbfyOperators_Email",
            table: "UmbfyOperators",
            column: "Email",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AdminAuditEvents");

        migrationBuilder.DropTable(
            name: "InternalNotes");

        migrationBuilder.DropTable(
            name: "OperatorAuthSessions");

        migrationBuilder.DropTable(
            name: "UmbfyOperators");

        migrationBuilder.DropIndex(
            name: "IX_SupportSubmissions_AssignedOperatorId",
            table: "SupportSubmissions");

        migrationBuilder.DropColumn(
            name: "AssignedOperatorId",
            table: "SupportSubmissions");

        migrationBuilder.DropColumn(
            name: "AssignedUtc",
            table: "SupportSubmissions");
    }
}

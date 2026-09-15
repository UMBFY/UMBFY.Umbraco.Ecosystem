using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

    /// <inheritdoc />
    public partial class MergeDevelopOutboxOps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CorrelationId",
                table: "CommercialOutboxMessages",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ErrorCategory",
                table: "CommercialOutboxMessages",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastAttemptUtc",
                table: "CommercialOutboxMessages",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommercialOutboxMessages_CorrelationId",
                table: "CommercialOutboxMessages",
                column: "CorrelationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CommercialOutboxMessages_CorrelationId",
                table: "CommercialOutboxMessages");

            migrationBuilder.DropColumn(
                name: "CorrelationId",
                table: "CommercialOutboxMessages");

            migrationBuilder.DropColumn(
                name: "ErrorCategory",
                table: "CommercialOutboxMessages");

            migrationBuilder.DropColumn(
                name: "LastAttemptUtc",
                table: "CommercialOutboxMessages");
        }
    }

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class AddBillingInvoicesRefundsDunning : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "PendingChangeEffectiveUtc",
            table: "OrgSubscriptions",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "PendingPlanId",
            table: "OrgSubscriptions",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "PendingPriceId",
            table: "OrgSubscriptions",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProviderChangeReference",
            table: "OrgSubscriptions",
            type: "TEXT",
            maxLength: 256,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "BillingAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                LegalName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                BillingEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                Line1 = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                Line2 = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                City = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                Region = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                PostalCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                CountryCode = table.Column<string>(type: "TEXT", maxLength: 2, nullable: true),
                TaxId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                TaxRegistrationType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                TaxExempt = table.Column<bool>(type: "INTEGER", nullable: false),
                TaxVerificationStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillingAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BillingNotificationHooks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "TEXT", nullable: true),
                DunningCaseId = table.Column<Guid>(type: "TEXT", nullable: true),
                Kind = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                PayloadKey = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                DeliveredUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillingNotificationHooks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CreditNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                InvoiceId = table.Column<Guid>(type: "TEXT", nullable: false),
                Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ProviderCreditNoteReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                AmountMinor = table.Column<long>(type: "INTEGER", nullable: false),
                Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Reason = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CreditNotes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DunningCases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "TEXT", nullable: false),
                InvoiceId = table.Column<Guid>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                FailureStartedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                LastAttemptUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                NextAttemptUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                GraceEndsUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                ResolvedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                FailureCategory = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DunningCases", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Invoices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "TEXT", nullable: true),
                PurchaseId = table.Column<Guid>(type: "TEXT", nullable: true),
                Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ProviderInvoiceReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                InvoiceNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                SubtotalMinor = table.Column<long>(type: "INTEGER", nullable: false),
                TaxMinor = table.Column<long>(type: "INTEGER", nullable: false),
                DiscountMinor = table.Column<long>(type: "INTEGER", nullable: false),
                TotalMinor = table.Column<long>(type: "INTEGER", nullable: false),
                AmountPaidMinor = table.Column<long>(type: "INTEGER", nullable: false),
                AmountDueMinor = table.Column<long>(type: "INTEGER", nullable: false),
                AmountRefundedMinor = table.Column<long>(type: "INTEGER", nullable: false),
                TaxInclusive = table.Column<bool>(type: "INTEGER", nullable: false),
                TaxJurisdiction = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                IssuedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                DueUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                PaidUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                FinalizedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                HostedInvoiceUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                ReceiptUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                IsFinalized = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invoices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PaymentRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                InvoiceId = table.Column<Guid>(type: "TEXT", nullable: true),
                SubscriptionId = table.Column<Guid>(type: "TEXT", nullable: true),
                Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ProviderPaymentReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                AmountMinor = table.Column<long>(type: "INTEGER", nullable: false),
                Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                PaidUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                FailureCategory = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                PaymentMethodBrand = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                PaymentMethodLast4 = table.Column<string>(type: "TEXT", maxLength: 4, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                AmountRefundedMinor = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Refunds",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                PaymentId = table.Column<Guid>(type: "TEXT", nullable: false),
                InvoiceId = table.Column<Guid>(type: "TEXT", nullable: true),
                Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ProviderRefundReference = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                AmountMinor = table.Column<long>(type: "INTEGER", nullable: false),
                Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                Reason = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                RequestedByOperatorId = table.Column<Guid>(type: "TEXT", nullable: true),
                RequestedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                CompletedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Refunds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InvoiceLines",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                InvoiceId = table.Column<Guid>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: true),
                PlanId = table.Column<Guid>(type: "TEXT", nullable: true),
                Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                UnitAmountMinor = table.Column<long>(type: "INTEGER", nullable: false),
                SubtotalMinor = table.Column<long>(type: "INTEGER", nullable: false),
                TaxMinor = table.Column<long>(type: "INTEGER", nullable: false),
                DiscountMinor = table.Column<long>(type: "INTEGER", nullable: false),
                TotalMinor = table.Column<long>(type: "INTEGER", nullable: false),
                PeriodStartUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                PeriodEndUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_InvoiceLines_Invoices_InvoiceId",
                    column: x => x.InvoiceId,
                    principalTable: "Invoices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BillingAccounts_OrganizationId",
            table: "BillingAccounts",
            column: "OrganizationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BillingNotificationHooks_OrganizationId",
            table: "BillingNotificationHooks",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_BillingNotificationHooks_PayloadKey",
            table: "BillingNotificationHooks",
            column: "PayloadKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CreditNotes_InvoiceId",
            table: "CreditNotes",
            column: "InvoiceId");

        migrationBuilder.CreateIndex(
            name: "IX_CreditNotes_OrganizationId",
            table: "CreditNotes",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_CreditNotes_Provider_ProviderCreditNoteReference",
            table: "CreditNotes",
            columns: new[] { "Provider", "ProviderCreditNoteReference" },
            unique: true,
            filter: "\"ProviderCreditNoteReference\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_DunningCases_OrganizationId",
            table: "DunningCases",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_DunningCases_SubscriptionId_Status",
            table: "DunningCases",
            columns: new[] { "SubscriptionId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_InvoiceLines_InvoiceId",
            table: "InvoiceLines",
            column: "InvoiceId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_OrganizationId",
            table: "Invoices",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_Provider_ProviderInvoiceReference",
            table: "Invoices",
            columns: new[] { "Provider", "ProviderInvoiceReference" },
            unique: true,
            filter: "\"ProviderInvoiceReference\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_SubscriptionId",
            table: "Invoices",
            column: "SubscriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentRecords_InvoiceId",
            table: "PaymentRecords",
            column: "InvoiceId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentRecords_OrganizationId",
            table: "PaymentRecords",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentRecords_Provider_ProviderPaymentReference",
            table: "PaymentRecords",
            columns: new[] { "Provider", "ProviderPaymentReference" },
            unique: true,
            filter: "\"ProviderPaymentReference\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Refunds_OrganizationId",
            table: "Refunds",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Refunds_PaymentId",
            table: "Refunds",
            column: "PaymentId");

        migrationBuilder.CreateIndex(
            name: "IX_Refunds_Provider_ProviderRefundReference",
            table: "Refunds",
            columns: new[] { "Provider", "ProviderRefundReference" },
            unique: true,
            filter: "\"ProviderRefundReference\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BillingAccounts");

        migrationBuilder.DropTable(
            name: "BillingNotificationHooks");

        migrationBuilder.DropTable(
            name: "CreditNotes");

        migrationBuilder.DropTable(
            name: "DunningCases");

        migrationBuilder.DropTable(
            name: "InvoiceLines");

        migrationBuilder.DropTable(
            name: "PaymentRecords");

        migrationBuilder.DropTable(
            name: "Refunds");

        migrationBuilder.DropTable(
            name: "Invoices");

        migrationBuilder.DropColumn(
            name: "PendingChangeEffectiveUtc",
            table: "OrgSubscriptions");

        migrationBuilder.DropColumn(
            name: "PendingPlanId",
            table: "OrgSubscriptions");

        migrationBuilder.DropColumn(
            name: "PendingPriceId",
            table: "OrgSubscriptions");

        migrationBuilder.DropColumn(
            name: "ProviderChangeReference",
            table: "OrgSubscriptions");
    }
}

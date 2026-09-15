using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.SqlServer;

/// <inheritdoc />
public partial class InitialSqlServer : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AdminAuditEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TimestampUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                OperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OperatorEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                Action = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TargetType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TargetId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Outcome = table.Column<int>(type: "int", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                DetailJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AdminAuditEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BillingAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LegalName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                BillingEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                Line1 = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                Line2 = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Region = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                PostalCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                CountryCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                TaxId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                TaxRegistrationType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                TaxExempt = table.Column<bool>(type: "bit", nullable: false),
                TaxVerificationStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillingAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BillingNotificationHooks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                DunningCaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Kind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                PayloadKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DeliveredUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillingNotificationHooks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CatalogPackages",
            columns: table => new
            {
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                LatestStableVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                DocumentationUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SupportedUmbracoVersions = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogPackages", x => x.PackageId);
            });

        migrationBuilder.CreateTable(
            name: "CheckoutSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderSessionReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CheckoutUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                ClientReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CheckoutSessions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CommercialOutboxMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                AggregateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Attempts = table.Column<int>(type: "int", nullable: false),
                LastError = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProcessedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                AvailableUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CommercialOutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CreditNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderCreditNoteReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CreditNotes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DunningCases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                FailureStartedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AttemptCount = table.Column<int>(type: "int", nullable: false),
                LastAttemptUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                NextAttemptUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                GraceEndsUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ResolvedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                FailureCategory = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DunningCases", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EntitlementAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntitlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AssignedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EntitlementAssignments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Entitlements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ValidFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ValidUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                InstallationLimit = table.Column<int>(type: "int", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Entitlements", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InternalNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TargetId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                AuthorOperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AuthorEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InternalNotes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Invoices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderInvoiceReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                InvoiceNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                SubtotalMinor = table.Column<long>(type: "bigint", nullable: false),
                TaxMinor = table.Column<long>(type: "bigint", nullable: false),
                DiscountMinor = table.Column<long>(type: "bigint", nullable: false),
                TotalMinor = table.Column<long>(type: "bigint", nullable: false),
                AmountPaidMinor = table.Column<long>(type: "bigint", nullable: false),
                AmountDueMinor = table.Column<long>(type: "bigint", nullable: false),
                AmountRefundedMinor = table.Column<long>(type: "bigint", nullable: false),
                TaxInclusive = table.Column<bool>(type: "bit", nullable: false),
                TaxJurisdiction = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                IssuedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                DueUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                PaidUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                FinalizedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                HostedInvoiceUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                ReceiptUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                IsFinalized = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invoices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Licenses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntitlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ValidFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ValidToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                GraceUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Licenses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                RelatedEntityType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                RelatedEntityId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                OccurredUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PayloadVersion = table.Column<int>(type: "int", nullable: false),
                DedupeKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                AttemptCount = table.Column<int>(type: "int", nullable: false),
                LastErrorCategory = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                LastError = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                LastAttemptUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                DeliveredUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationPreferences",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                EmailEnabled = table.Column<bool>(type: "bit", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationPreferences", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Organizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Organizations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrgSubscriptions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderCustomerReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                ProviderSubscriptionReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                ProviderCheckoutSessionReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                StartedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CurrentPeriodStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CurrentPeriodEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CancelRequestedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                EffectiveEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CanceledUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                TrialEndsUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                PendingPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PendingPriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PendingChangeEffectiveUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ProviderChangeReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrgSubscriptions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PackageChannelPreferences",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PreferredChannel = table.Column<int>(type: "int", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PackageChannelPreferences", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PackageReleases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Version = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Channel = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                SupportStatus = table.Column<int>(type: "int", nullable: false),
                ReleasedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                SupportedUmbracoRange = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                MinimumHubVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Summary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                ChangesMarkdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                FixesMarkdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                BreakingChangesMarkdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UpgradeNotesMarkdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ChangelogUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                PackageDownloadUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                NugetPackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                IsSecurityUpdate = table.Column<bool>(type: "bit", nullable: false),
                IsCritical = table.Column<bool>(type: "bit", nullable: false),
                IsBreakingChange = table.Column<bool>(type: "bit", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                PublishedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PackageReleases", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PackageUpdateNotificationStates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TargetVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                FirstSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DismissedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                AcknowledgedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PackageUpdateNotificationStates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PaymentProviderCatalogMappings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ProviderMode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ProviderProductReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                ProviderPriceReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                IdempotencyKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SyncStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                LastSyncError = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                LastSyncedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentProviderCatalogMappings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PaymentRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderPaymentReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                PaidUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                FailureCategory = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                PaymentMethodBrand = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                PaymentMethodLast4 = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AmountRefundedMinor = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PortalUsers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                PasswordSalt = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SecurityStamp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                FailedLoginCount = table.Column<int>(type: "int", nullable: false),
                LockoutEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                EmailVerifiedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                PasswordChangedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastLoginUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PortalUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProcessedPaymentEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderEventId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                EventType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                PayloadHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                ProcessedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProcessedPaymentEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProductPlans",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                BillingType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                BillingInterval = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                TrialDays = table.Column<int>(type: "int", nullable: false),
                InstallationLimit = table.Column<int>(type: "int", nullable: false),
                EntitlementType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                FeaturesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                RequiresManualProvisioning = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "Draft"),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductPlans", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProductPrices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                BillingInterval = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderPriceReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                EffectiveUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductPrices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Products",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Sku = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                DocumentationUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                IconUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Products", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Purchases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                PurchasedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Purchases", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Refunds",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProviderRefundReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                RequestedByOperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RequestedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Refunds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SupportPublicReplies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SupportSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Body = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                AuthorOperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AuthorOperatorEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupportPublicReplies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UmbfyOperators",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                PasswordSalt = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Role = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                SecurityStamp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                FailedLoginCount = table.Column<int>(type: "int", nullable: false),
                LockoutEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LastLoginUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UmbfyOperators", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InvoiceLines",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Description = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Quantity = table.Column<int>(type: "int", nullable: false),
                UnitAmountMinor = table.Column<long>(type: "bigint", nullable: false),
                SubtotalMinor = table.Column<long>(type: "bigint", nullable: false),
                TaxMinor = table.Column<long>(type: "bigint", nullable: false),
                DiscountMinor = table.Column<long>(type: "bigint", nullable: false),
                TotalMinor = table.Column<long>(type: "bigint", nullable: false),
                PeriodStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                PeriodEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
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

        migrationBuilder.CreateTable(
            name: "NotificationDeliveries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                NotificationEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Channel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Recipient = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                TemplateKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                AttemptCount = table.Column<int>(type: "int", nullable: false),
                FailureCategory = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                FailureDetail = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                ProviderMessageId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                SentUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationDeliveries", x => x.Id);
                table.ForeignKey(
                    name: "FK_NotificationDeliveries_NotificationEvents_NotificationEventId",
                    column: x => x.NotificationEventId,
                    principalTable: "NotificationEvents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Installations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InstallationKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                Domain = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: true),
                Environment = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                UmbracoVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                HubVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CredentialHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CredentialSalt = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CredentialRevoked = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Installations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Installations_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OrganizationMemberships",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Role = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationMemberships", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrganizationMemberships_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_OrganizationMemberships_PortalUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "PortalUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PortalAuthSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RefreshTokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SecurityStamp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RevokedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LastSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                IpAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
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
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Purpose = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ConsumedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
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

        migrationBuilder.CreateTable(
            name: "OperatorAuthSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RefreshTokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RevokedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true)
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

        migrationBuilder.CreateTable(
            name: "InstallationPackages",
            columns: table => new
            {
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Version = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                FirstSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastSeenUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastReportedHubVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                LastReportedUmbracoVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                ReportingStatus = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstallationPackages", x => new { x.InstallationId, x.PackageId });
                table.ForeignKey(
                    name: "FK_InstallationPackages_Installations_InstallationId",
                    column: x => x.InstallationId,
                    principalTable: "Installations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Ratings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                UserKeyHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Score = table.Column<int>(type: "int", nullable: false),
                Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Ratings", x => x.Id);
                table.ForeignKey(
                    name: "FK_Ratings_Installations_InstallationId",
                    column: x => x.InstallationId,
                    principalTable: "Installations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SupportSubmissions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClientSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InstallationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PackageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                PackageVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Type = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                Severity = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                DiagnosticsIncluded = table.Column<bool>(type: "bit", nullable: false),
                DiagnosticsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AssignedOperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AssignedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupportSubmissions", x => x.Id);
                table.ForeignKey(
                    name: "FK_SupportSubmissions_Installations_InstallationId",
                    column: x => x.InstallationId,
                    principalTable: "Installations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SupportAttachments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StorageKey = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                OriginalFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupportAttachments", x => x.Id);
                table.ForeignKey(
                    name: "FK_SupportAttachments_SupportSubmissions_SubmissionId",
                    column: x => x.SubmissionId,
                    principalTable: "SupportSubmissions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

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
            filter: "[ProviderCreditNoteReference] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_DunningCases_OrganizationId",
            table: "DunningCases",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_DunningCases_SubscriptionId_Status",
            table: "DunningCases",
            columns: new[] { "SubscriptionId", "Status" });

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
            name: "IX_Entitlements_OrganizationId_ProductId",
            table: "Entitlements",
            columns: new[] { "OrganizationId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_Entitlements_OrganizationId_SourceType_SourceId",
            table: "Entitlements",
            columns: new[] { "OrganizationId", "SourceType", "SourceId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Installations_InstallationKey",
            table: "Installations",
            column: "InstallationKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Installations_OrganizationId",
            table: "Installations",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_InternalNotes_TargetType_TargetId_CreatedUtc",
            table: "InternalNotes",
            columns: new[] { "TargetType", "TargetId", "CreatedUtc" });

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
            filter: "[ProviderInvoiceReference] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_SubscriptionId",
            table: "Invoices",
            column: "SubscriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_Licenses_EntitlementId_InstallationId",
            table: "Licenses",
            columns: new[] { "EntitlementId", "InstallationId" },
            unique: true,
            filter: "[EntitlementId] IS NOT NULL AND [InstallationId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Licenses_OrganizationId_ProductId",
            table: "Licenses",
            columns: new[] { "OrganizationId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDeliveries_NotificationEventId",
            table: "NotificationDeliveries",
            column: "NotificationEventId");

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDeliveries_Status_CreatedUtc",
            table: "NotificationDeliveries",
            columns: new[] { "Status", "CreatedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationEvents_DedupeKey",
            table: "NotificationEvents",
            column: "DedupeKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationEvents_OrganizationId",
            table: "NotificationEvents",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_NotificationEvents_Status_CreatedUtc",
            table: "NotificationEvents",
            columns: new[] { "Status", "CreatedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationPreferences_UserId_Category",
            table: "NotificationPreferences",
            columns: new[] { "UserId", "Category" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OperatorAuthSessions_OperatorId",
            table: "OperatorAuthSessions",
            column: "OperatorId");

        migrationBuilder.CreateIndex(
            name: "IX_OperatorAuthSessions_RefreshTokenHash",
            table: "OperatorAuthSessions",
            column: "RefreshTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationMemberships_OrganizationId_UserId",
            table: "OrganizationMemberships",
            columns: new[] { "OrganizationId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationMemberships_UserId",
            table: "OrganizationMemberships",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_Name",
            table: "Organizations",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_OrgSubscriptions_OrganizationId",
            table: "OrgSubscriptions",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_OrgSubscriptions_ProviderSubscriptionReference",
            table: "OrgSubscriptions",
            column: "ProviderSubscriptionReference",
            unique: true,
            filter: "[ProviderSubscriptionReference] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_PackageChannelPreferences_OrganizationId_InstallationId",
            table: "PackageChannelPreferences",
            columns: new[] { "OrganizationId", "InstallationId" },
            unique: true,
            filter: "[InstallationId] IS NOT NULL");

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

        migrationBuilder.CreateIndex(
            name: "IX_PaymentProviderCatalogMappings_IdempotencyKey",
            table: "PaymentProviderCatalogMappings",
            column: "IdempotencyKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PaymentProviderCatalogMappings_Provider_ProviderMode_PriceId",
            table: "PaymentProviderCatalogMappings",
            columns: new[] { "Provider", "ProviderMode", "PriceId" });

        migrationBuilder.CreateIndex(
            name: "IX_PaymentProviderCatalogMappings_Provider_ProviderMode_ProductId",
            table: "PaymentProviderCatalogMappings",
            columns: new[] { "Provider", "ProviderMode", "ProductId" });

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
            filter: "[ProviderPaymentReference] IS NOT NULL");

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

        migrationBuilder.CreateIndex(
            name: "IX_PortalUsers_Email",
            table: "PortalUsers",
            column: "Email",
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
            name: "IX_Products_Code",
            table: "Products",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_Sku",
            table: "Products",
            column: "Sku",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Purchases_OrganizationId",
            table: "Purchases",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Ratings_InstallationId_PackageId_UserKeyHash",
            table: "Ratings",
            columns: new[] { "InstallationId", "PackageId", "UserKeyHash" },
            unique: true);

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
            filter: "[ProviderRefundReference] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_SupportAttachments_StorageKey",
            table: "SupportAttachments",
            column: "StorageKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SupportAttachments_SubmissionId",
            table: "SupportAttachments",
            column: "SubmissionId");

        migrationBuilder.CreateIndex(
            name: "IX_SupportPublicReplies_SupportSubmissionId",
            table: "SupportPublicReplies",
            column: "SupportSubmissionId");

        migrationBuilder.CreateIndex(
            name: "IX_SupportSubmissions_AssignedOperatorId",
            table: "SupportSubmissions",
            column: "AssignedOperatorId");

        migrationBuilder.CreateIndex(
            name: "IX_SupportSubmissions_InstallationId_ClientSubmissionId",
            table: "SupportSubmissions",
            columns: new[] { "InstallationId", "ClientSubmissionId" },
            unique: true,
            filter: "[InstallationId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_SupportSubmissions_OrganizationId_ClientSubmissionId",
            table: "SupportSubmissions",
            columns: new[] { "OrganizationId", "ClientSubmissionId" });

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
            name: "BillingAccounts");

        migrationBuilder.DropTable(
            name: "BillingNotificationHooks");

        migrationBuilder.DropTable(
            name: "CatalogPackages");

        migrationBuilder.DropTable(
            name: "CheckoutSessions");

        migrationBuilder.DropTable(
            name: "CommercialOutboxMessages");

        migrationBuilder.DropTable(
            name: "CreditNotes");

        migrationBuilder.DropTable(
            name: "DunningCases");

        migrationBuilder.DropTable(
            name: "EntitlementAssignments");

        migrationBuilder.DropTable(
            name: "Entitlements");

        migrationBuilder.DropTable(
            name: "InstallationPackages");

        migrationBuilder.DropTable(
            name: "InternalNotes");

        migrationBuilder.DropTable(
            name: "InvoiceLines");

        migrationBuilder.DropTable(
            name: "Licenses");

        migrationBuilder.DropTable(
            name: "NotificationDeliveries");

        migrationBuilder.DropTable(
            name: "NotificationPreferences");

        migrationBuilder.DropTable(
            name: "OperatorAuthSessions");

        migrationBuilder.DropTable(
            name: "OrganizationMemberships");

        migrationBuilder.DropTable(
            name: "OrgSubscriptions");

        migrationBuilder.DropTable(
            name: "PackageChannelPreferences");

        migrationBuilder.DropTable(
            name: "PackageReleases");

        migrationBuilder.DropTable(
            name: "PackageUpdateNotificationStates");

        migrationBuilder.DropTable(
            name: "PaymentProviderCatalogMappings");

        migrationBuilder.DropTable(
            name: "PaymentRecords");

        migrationBuilder.DropTable(
            name: "PortalAuthSessions");

        migrationBuilder.DropTable(
            name: "PortalSecurityTokens");

        migrationBuilder.DropTable(
            name: "ProcessedPaymentEvents");

        migrationBuilder.DropTable(
            name: "ProductPlans");

        migrationBuilder.DropTable(
            name: "ProductPrices");

        migrationBuilder.DropTable(
            name: "Products");

        migrationBuilder.DropTable(
            name: "Purchases");

        migrationBuilder.DropTable(
            name: "Ratings");

        migrationBuilder.DropTable(
            name: "Refunds");

        migrationBuilder.DropTable(
            name: "SupportAttachments");

        migrationBuilder.DropTable(
            name: "SupportPublicReplies");

        migrationBuilder.DropTable(
            name: "Invoices");

        migrationBuilder.DropTable(
            name: "NotificationEvents");

        migrationBuilder.DropTable(
            name: "UmbfyOperators");

        migrationBuilder.DropTable(
            name: "PortalUsers");

        migrationBuilder.DropTable(
            name: "SupportSubmissions");

        migrationBuilder.DropTable(
            name: "Installations");

        migrationBuilder.DropTable(
            name: "Organizations");
    }
}

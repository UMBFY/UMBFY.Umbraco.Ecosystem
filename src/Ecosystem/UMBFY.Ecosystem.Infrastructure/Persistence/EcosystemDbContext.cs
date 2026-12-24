using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence;

public sealed class EcosystemDbContext : DbContext
{
    public EcosystemDbContext(DbContextOptions<EcosystemDbContext> options)
        : base(options)
    {
    }

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Installation> Installations => Set<Installation>();

    public DbSet<InstallationActivationRequest> InstallationActivationRequests =>
        Set<InstallationActivationRequest>();

    public DbSet<InstallationPackage> InstallationPackages => Set<InstallationPackage>();

    public DbSet<CatalogPackage> CatalogPackages => Set<CatalogPackage>();

    public DbSet<SupportSubmission> SupportSubmissions => Set<SupportSubmission>();

    public DbSet<SupportAttachment> SupportAttachments => Set<SupportAttachment>();

    public DbSet<Rating> Ratings => Set<Rating>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductPlan> ProductPlans => Set<ProductPlan>();

    public DbSet<PlanBundleItem> PlanBundleItems => Set<PlanBundleItem>();

    public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();

    public DbSet<PaymentProviderCatalogMapping> PaymentProviderCatalogMappings => Set<PaymentProviderCatalogMapping>();

    public DbSet<OrgSubscription> OrgSubscriptions => Set<OrgSubscription>();

    public DbSet<Purchase> Purchases => Set<Purchase>();

    public DbSet<CheckoutSession> CheckoutSessions => Set<CheckoutSession>();

    public DbSet<License> Licenses => Set<License>();

    public DbSet<Entitlement> Entitlements => Set<Entitlement>();

    public DbSet<EntitlementAssignment> EntitlementAssignments => Set<EntitlementAssignment>();

    public DbSet<ProcessedPaymentEvent> ProcessedPaymentEvents => Set<ProcessedPaymentEvent>();

    public DbSet<CommercialOutboxMessage> CommercialOutboxMessages => Set<CommercialOutboxMessage>();

    public DbSet<PackageRelease> PackageReleases => Set<PackageRelease>();

    public DbSet<PackageChannelPreference> PackageChannelPreferences => Set<PackageChannelPreference>();

    public DbSet<PackageUpdateNotificationState> PackageUpdateNotificationStates => Set<PackageUpdateNotificationState>();

    public DbSet<PortalUser> PortalUsers => Set<PortalUser>();

    public DbSet<OrganizationMembership> OrganizationMemberships => Set<OrganizationMembership>();

    public DbSet<PortalSecurityToken> PortalSecurityTokens => Set<PortalSecurityToken>();

    public DbSet<PortalAuthSession> PortalAuthSessions => Set<PortalAuthSession>();

    public DbSet<UmbfyOperator> UmbfyOperators => Set<UmbfyOperator>();

    public DbSet<OperatorAuthSession> OperatorAuthSessions => Set<OperatorAuthSession>();

    public DbSet<AdminAuditEvent> AdminAuditEvents => Set<AdminAuditEvent>();

    public DbSet<InternalNote> InternalNotes => Set<InternalNote>();

    public DbSet<BillingAccount> BillingAccounts => Set<BillingAccount>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();

    public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();

    public DbSet<Refund> Refunds => Set<Refund>();

    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();

    public DbSet<DunningCase> DunningCases => Set<DunningCase>();

    public DbSet<BillingNotificationHook> BillingNotificationHooks => Set<BillingNotificationHook>();

    public DbSet<NotificationEvent> NotificationEvents => Set<NotificationEvent>();

    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<SupportPublicReply> SupportPublicReplies => Set<SupportPublicReply>();

    public DbSet<IssuedLicenceKey> IssuedLicenceKeys => Set<IssuedLicenceKey>();

    public DbSet<AnonymousUsageReport> AnonymousUsageReports => Set<AnonymousUsageReport>();

    public DbSet<AllowanceUse> AllowanceUses => Set<AllowanceUse>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EcosystemDbContext).Assembly);
        ApplyProviderSpecificModel(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// SQL Server vs SQLite differences that must not leak into Domain.
    /// Documented provider-specific paths: RowVersion type, filtered unique indexes.
    /// </summary>
    private void ApplyProviderSpecificModel(ModelBuilder modelBuilder)
    {
        bool sqlServer = Database.IsSqlServer();
        bool sqlite = Database.IsSqlite();

        if (sqlServer)
        {
            modelBuilder.Entity<BillingAccount>()
                .Property(x => x.RowVersion)
                .IsRowVersion();

            ApplySqlServerFilteredUniques(modelBuilder);
        }
        else if (sqlite)
        {
            modelBuilder.Entity<BillingAccount>()
                .Property(x => x.RowVersion)
                .HasColumnType("BLOB");

            ApplySqliteFilteredUniques(modelBuilder);
        }
    }

    private static void ApplySqlServerFilteredUniques(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Invoice>()
            .HasIndex(x => new { x.Provider, x.ProviderInvoiceReference })
            .IsUnique()
            .HasDatabaseName("IX_Invoices_Provider_ProviderInvoiceReference")
            .HasFilter("[ProviderInvoiceReference] IS NOT NULL");

        modelBuilder.Entity<PaymentRecord>()
            .HasIndex(x => new { x.Provider, x.ProviderPaymentReference })
            .IsUnique()
            .HasDatabaseName("IX_PaymentRecords_Provider_ProviderPaymentReference")
            .HasFilter("[ProviderPaymentReference] IS NOT NULL");

        modelBuilder.Entity<Refund>()
            .HasIndex(x => new { x.Provider, x.ProviderRefundReference })
            .IsUnique()
            .HasDatabaseName("IX_Refunds_Provider_ProviderRefundReference")
            .HasFilter("[ProviderRefundReference] IS NOT NULL");

        modelBuilder.Entity<CreditNote>()
            .HasIndex(x => new { x.Provider, x.ProviderCreditNoteReference })
            .IsUnique()
            .HasDatabaseName("IX_CreditNotes_Provider_ProviderCreditNoteReference")
            .HasFilter("[ProviderCreditNoteReference] IS NOT NULL");
    }

    private static void ApplySqliteFilteredUniques(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Invoice>()
            .HasIndex(x => new { x.Provider, x.ProviderInvoiceReference })
            .IsUnique()
            .HasDatabaseName("IX_Invoices_Provider_ProviderInvoiceReference")
            .HasFilter("\"ProviderInvoiceReference\" IS NOT NULL");

        modelBuilder.Entity<PaymentRecord>()
            .HasIndex(x => new { x.Provider, x.ProviderPaymentReference })
            .IsUnique()
            .HasDatabaseName("IX_PaymentRecords_Provider_ProviderPaymentReference")
            .HasFilter("\"ProviderPaymentReference\" IS NOT NULL");

        modelBuilder.Entity<Refund>()
            .HasIndex(x => new { x.Provider, x.ProviderRefundReference })
            .IsUnique()
            .HasDatabaseName("IX_Refunds_Provider_ProviderRefundReference")
            .HasFilter("\"ProviderRefundReference\" IS NOT NULL");

        modelBuilder.Entity<CreditNote>()
            .HasIndex(x => new { x.Provider, x.ProviderCreditNoteReference })
            .IsUnique()
            .HasDatabaseName("IX_CreditNotes_Provider_ProviderCreditNoteReference")
            .HasFilter("\"ProviderCreditNoteReference\" IS NOT NULL");
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Infrastructure.Attachments;
using UMBFY.Ecosystem.Infrastructure.Licensing;
using UMBFY.Ecosystem.Infrastructure.Operations;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Infrastructure.DependencyInjection;

public static class EcosystemInfrastructureExtensions
{
    public static IServiceCollection AddEcosystemInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<EcosystemDbOptions>(configuration.GetSection(EcosystemDbOptions.SectionName));
        services.Configure<EcosystemDatabaseOptions>(configuration.GetSection(EcosystemDatabaseOptions.SectionName));
        services.Configure<EcosystemPortalOptions>(configuration.GetSection(EcosystemPortalOptions.SectionName));
        services.Configure<EcosystemEmailOptions>(configuration.GetSection(EcosystemEmailOptions.SectionName));
        services.Configure<EcosystemCommerceOptions>(configuration.GetSection(EcosystemCommerceOptions.SectionName));
        services.Configure<EcosystemPackageFeedOptions>(configuration.GetSection(EcosystemPackageFeedOptions.SectionName));
        services.Configure<EcosystemReleaseOptions>(configuration.GetSection(EcosystemReleaseOptions.SectionName));
        services.Configure<EcosystemAdminOptions>(configuration.GetSection(EcosystemAdminOptions.SectionName));
        services.Configure<EcosystemNotificationOptions>(configuration.GetSection(EcosystemNotificationOptions.SectionName));
        services.Configure<EcosystemHostingOptions>(configuration.GetSection(EcosystemHostingOptions.SectionName));
        services.Configure<EcosystemLicenceSigningOptions>(configuration.GetSection(EcosystemLicenceSigningOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<LicenceSignerProvider>();
        services.AddScoped<IAdminLicenceKeyService, AdminLicenceKeyService>();

        services.AddSingleton<StartupValidationState>();
        services.AddSingleton<IOperationalAlertSink, LoggingOperationalAlertSink>();
        services.AddSingleton<ProductionStartupValidator>();
        services.AddHealthChecks()
            .AddCheck<CriticalConfigurationHealthCheck>("config", tags: ["ready"])
            .AddCheck<OutboxStoreHealthCheck>("outbox", tags: ["ready"]);


        services.AddSingleton<EcosystemDatabaseStartupValidator>();
        services.AddScoped<IDatabaseBackupService>(sp =>
        {
            EcosystemDatabaseOptions dbOptions =
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EcosystemDatabaseOptions>>().Value;
            return dbOptions.Provider switch
            {
                EcosystemDatabaseProvider.Sqlite =>
                    ActivatorUtilities.CreateInstance<SqliteDatabaseBackupService>(sp),
                EcosystemDatabaseProvider.SqlServer =>
                    ActivatorUtilities.CreateInstance<ManagedSqlDatabaseBackupService>(sp),
                _ => throw new InvalidOperationException(
                    $"Unsupported Ecosystem:Database:Provider '{dbOptions.Provider}'."),
            };
        });

        services.AddDbContext<EcosystemDbContext>((sp, options) =>
        {
            EcosystemDatabaseOptions dbOptions =
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EcosystemDatabaseOptions>>().Value;
            Microsoft.Extensions.Hosting.IHostEnvironment env =
                sp.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>();
            string connectionString = EcosystemDatabaseValidator.ResolveConnectionString(
                dbOptions,
                configuration.GetConnectionString("Default"),
                env);
            EcosystemDbContextConfiguration.Configure(options, dbOptions, connectionString);
        });

        services.AddSingleton<ICredentialHasher, Pbkdf2CredentialHasher>();
        services.AddSingleton<IPortalTokenService, PortalTokenService>();
        services.AddSingleton<DevelopmentEmailSender>();
        services.AddSingleton<SmtpEmailSender>();
        services.AddSingleton<IEmailSender>(sp =>
            EcosystemEmailSenderFactory.Create(sp, sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EcosystemEmailOptions>>()));
        services.AddSingleton<ISecurityAuditLogger, SecurityAuditLogger>();
        services.AddSingleton<INotificationTemplateRenderer, NotificationTemplateRenderer>();
        services.AddScoped<INotificationPublisher, NotificationPublisher>();
        services.AddScoped<INotificationDeliveryService, NotificationDeliveryService>();
        services.AddScoped<IOnboardingStatusService, OnboardingStatusService>();
        services.AddScoped<INotificationPreferenceService, NotificationPreferenceService>();
        services.AddScoped<IAdminNotificationQueryService, AdminNotificationQueryService>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IInstallationService, InstallationService>();
        services.AddScoped<IInstallationActivationService, InstallationActivationService>();
        services.AddScoped<IPackageCatalogService, PackageCatalogService>();
        services.AddScoped<ISupportSubmissionService, SupportSubmissionService>();
        services.AddScoped<IPublicSupportReportService, PublicSupportReportService>();
        services.AddScoped<IAnonymousUsageService, AnonymousUsageService>();
        services.AddScoped<IRatingService, RatingService>();
        services.AddScoped<IPortalAuthorizationService, PortalAuthorizationService>();
        services.AddScoped<IPortalSecurityTokenService, PortalSecurityTokenService>();
        services.AddScoped<IPortalAuthService, PortalAuthService>();
        services.AddScoped<IPortalOrganizationService, PortalOrganizationService>();
        services.AddScoped<IPortalDashboardService, PortalDashboardService>();
        services.AddScoped<IPortalInstallationService, PortalInstallationService>();
        services.AddScoped<IPortalLicenseService, PortalLicenseService>();
        services.AddScoped<IPortalPackageService, PortalPackageService>();
        services.AddScoped<IPortalSupportService, PortalSupportService>();
        services.AddSingleton<ISupportAttachmentStore, FileSupportAttachmentStore>();

        services.AddHttpClient(nameof(StripePaymentProvider));
        services.AddScoped<TestPaymentProvider>();
        services.AddScoped<StripePaymentProvider>();
        services.AddScoped<PaymentProviderFactory>();
        services.AddScoped<IPaymentProvider>(sp => sp.GetRequiredService<PaymentProviderFactory>().Resolve());

        services.AddScoped<TestPaymentCatalogProvider>();
        services.AddScoped<StripePaymentCatalogProvider>();
        services.AddScoped<PaymentCatalogProviderFactory>();
        services.AddScoped<IAdminCatalogManagementService, AdminCatalogManagementService>();
        services.AddScoped<IAdminEntitlementGrantService, AdminEntitlementGrantService>();

        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<IPaymentWebhookService, PaymentWebhookService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IPurchaseReadService, PurchaseReadService>();
        services.AddScoped<IEntitlementService, EntitlementService>();
        services.AddScoped<ILicenseIssuanceService, LicenseIssuanceService>();
        services.AddScoped<IEntitlementAutoAssignmentService, EntitlementAutoAssignmentService>();
        services.AddScoped<IFreePlanService, FreePlanService>();
        services.AddScoped<IAllowanceService, AllowanceService>();
        services.AddScoped<IPackageCatalogSyncService, PackageCatalogSyncService>();
        services.AddHttpClient<IPackageFeed, NuGetPackageFeed>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(30);
            // The feed asks clients to identify themselves; a product name with no customer detail
            // in it is all it needs.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("UMBFY-Ecosystem/1.0");
        });
        services.AddScoped<IPlanBundleService, PlanBundleService>();
        services.AddScoped<IPlanBundleExpansionService, PlanBundleExpansionService>();
        services.AddScoped<IInstallationLicenseQueryService, InstallationLicenseQueryService>();
        services.AddScoped<IPackageReleaseCatalog, PackageReleaseCatalog>();
        services.AddScoped<IPackageUpdateEvaluator, PackageUpdateEvaluator>();
        services.AddScoped<IPackageReleasePublisher, PackageReleasePublisher>();
        services.AddScoped<ICommercialOutboxProcessor, CommercialOutboxProcessor>();
        services.AddScoped<ICommercialReconciliationService, CommercialReconciliationService>();
        services.AddScoped<IBillingAccountService, BillingAccountService>();
        services.AddScoped<IBillingLedgerService, BillingLedgerService>();
        services.AddScoped<IDunningService, DunningService>();
        services.AddScoped<IRefundService, RefundService>();
        services.AddScoped<IBillingReconciliationService, BillingReconciliationService>();
        services.AddScoped<IPortalBillingService, PortalBillingService>();
        services.AddScoped<IAdminFinanceService, AdminFinanceService>();
        services.AddScoped<IBillingNotificationDeliveryService, BillingNotificationDeliveryService>();
        services.AddHostedService<PackageCatalogSyncHostedService>();
        services.AddHostedService<CommercialOutboxHostedService>();
        services.AddHostedService<DunningBillingHostedService>();
        services.AddHostedService<NotificationSchedulerService>();
        services.AddHostedService<DatabaseBackupHostedService>();

        services.AddSingleton<IAdminTokenService, AdminTokenService>();
        services.AddScoped<IAdminAuditService, AdminAuditService>();
        services.AddScoped<IAdminAuthService, AdminAuthService>();
        services.AddScoped<IAdminDashboardService, AdminDashboardService>();
        services.AddScoped<IAdminInternalNoteService, AdminInternalNoteService>();
        services.AddScoped<IAdminOrganizationQueryService, AdminOrganizationQueryService>();
        services.AddScoped<IAdminInstallationQueryService, AdminInstallationQueryService>();
        services.AddScoped<IAdminCommerceQueryService, AdminCommerceQueryService>();
        services.AddScoped<IAdminLicenseOpsService, AdminLicenseOpsService>();
        services.AddScoped<IAdminReleaseOpsService, AdminReleaseOpsService>();
        services.AddScoped<IAdminSupportOpsService, AdminSupportOpsService>();
        services.AddScoped<IAdminFeedbackQueryService, AdminFeedbackQueryService>();
        services.AddScoped<IAdminCatalogQueryService, AdminCatalogQueryService>();
        services.AddScoped<IAdminOperationsService, AdminOperationsService>();
        services.AddScoped<IAdminSearchService, AdminSearchService>();

        return services;
    }

    /// <summary>
    /// Legacy connection-string sniffing for design-time tooling only.
    /// Runtime wiring must use <see cref="EcosystemDbContextConfiguration"/>.
    /// </summary>
    [Obsolete("Use EcosystemDbContextConfiguration with Ecosystem:Database:Provider.")]
    public static void ConfigureProvider(DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        if (connectionString.Contains("Initial Catalog=", StringComparison.OrdinalIgnoreCase)
            || (connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase)
                && !connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase)))
        {
            options.UseSqlServer(connectionString);
            return;
        }

        options.UseSqlite(connectionString);
    }
}


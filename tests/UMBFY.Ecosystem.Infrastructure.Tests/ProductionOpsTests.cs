using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Operations;
using UMBFY.Ecosystem.Infrastructure.Options;
using Xunit;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class ProductionOpsTests
{
    [Fact]
    public void Production_startup_rejects_demo_signing_keys()
    {
        IConfiguration configuration = BuildConfig(
            connectionString: "Server=prod.db;Database=umbfy;User Id=u;Password=p;",
            portalKey: "dev-only-umbfy-portal-signing-key-32b!",
            adminKey: "prod-admin-signing-key-value-32chars!!",
            commerceProvider: "Stripe",
            stripeSecret: "sk_live_valid_looking_secret_value",
            stripeWebhook: "whsec_valid_looking_secret_value");

        ProductionStartupValidator validator = CreateValidator(configuration, isProduction: true);
        Assert.Throws<InvalidOperationException>(() => validator.Validate());
    }

    [Fact]
    public void Development_startup_allows_demo_keys()
    {
        IConfiguration configuration = BuildConfig(
            connectionString: "Data Source=umbfy-ecosystem.db",
            portalKey: "dev-only-umbfy-portal-signing-key-32b!",
            adminKey: "dev-only-umbfy-admin-signing-key-32b!!",
            commerceProvider: "Test",
            stripeSecret: "",
            stripeWebhook: "");

        ProductionStartupValidator validator = CreateValidator(configuration, isProduction: false);
        ProductionStartupReport report = validator.Validate();
        Assert.Empty(report.FatalErrors);
    }

    [Fact]
    public void Log_redaction_masks_bearer_and_jwt()
    {
        string input = "Authorization: Bearer abc.def.ghi cookie=secret password=hunter2 eyJhbGciOiJIUzI1NiJ9.aaa.bbb";
        string redacted = LogRedaction.Redact(input);
        Assert.DoesNotContain("abc.def.ghi", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9.aaa.bbb", redacted, StringComparison.Ordinal);
        Assert.True(LogRedaction.IsSensitiveKey("JwtSigningKey"));
        Assert.True(LogRedaction.IsSensitiveKey("StripeSecretKey"));
        Assert.False(LogRedaction.IsSensitiveKey("OrganizationId"));
    }

    [Fact]
    public async Task Alert_sink_dedupes_within_cooldown()
    {
        var options = MsOptions.Create(new EcosystemHostingOptions { AlertCooldownMinutes = 30 });
        var sink = new LoggingOperationalAlertSink(NullLogger<LoggingOperationalAlertSink>.Instance, options);

        await sink.RaiseAsync(new OperationalAlert
        {
            DedupeKey = "db-down",
            Title = "Database unavailable",
            Severity = OperationalAlertSeverity.Critical,
            Category = OperationalErrorCategory.DatabaseUnavailable,
        });

        await sink.RaiseAsync(new OperationalAlert
        {
            DedupeKey = "db-down",
            Title = "Database unavailable",
            Severity = OperationalAlertSeverity.Critical,
            Category = OperationalErrorCategory.DatabaseUnavailable,
        });

        IReadOnlyList<OperationalAlertStateDto> active = await sink.ListActiveAsync();
        Assert.Single(active);
        Assert.Equal(2, active[0].Count);

        await sink.ResolveAsync("db-down");
        active = await sink.ListActiveAsync();
        Assert.Empty(active);
    }

    [Fact]
    public async Task Sqlite_backup_copies_file_and_surfaces_verify_failure_for_invalid_db()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "umbfy-hub10-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        string dbPath = Path.Combine(tempRoot, "source.db");
        await File.WriteAllBytesAsync(
            dbPath,
            [0x53, 0x51, 0x4C, 0x69, 0x74, 0x65, 0x20, 0x66, 0x6F, 0x72, 0x6D, 0x61, 0x74, 0x20, 0x33, 0x00]);

        try
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Default"] = $"Data Source={dbPath}",
                })
                .Build();

            var hosting = MsOptions.Create(new EcosystemHostingOptions
            {
                BackupDirectory = Path.Combine(tempRoot, "backups"),
                BackupRetentionDays = 7,
                AlertCooldownMinutes = 1,
            });

            var alerts = new LoggingOperationalAlertSink(NullLogger<LoggingOperationalAlertSink>.Instance, hosting);
            var service = new SqliteDatabaseBackupService(
                configuration,
                hosting,
                alerts,
                NullLogger<SqliteDatabaseBackupService>.Instance);

            DatabaseBackupResult backup = await service.CreateBackupAsync();
            Assert.True(backup.Succeeded, backup.ErrorMessage);
            Assert.False(string.IsNullOrWhiteSpace(backup.BackupFileName));

            DatabaseRestoreVerificationResult verify = await service.VerifyLatestBackupAsync();
            Assert.False(verify.Succeeded);

            DatabaseBackupStatusDto status = await service.GetStatusAsync();
            Assert.NotNull(status.LastSuccessfulBackupUtc);
            Assert.Equal(false, status.LastRestoreVerificationSucceeded);
        }
        finally
        {
            try
            {
                Directory.Delete(tempRoot, recursive: true);
            }
            catch
            {
                // best effort
            }
        }
    }

    private static ProductionStartupValidator CreateValidator(IConfiguration configuration, bool isProduction)
    {
        IHostEnvironment env = new HostEnvironmentStub(
            isProduction ? Environments.Production : Environments.Development);

        return new ProductionStartupValidator(
            configuration,
            env,
            MsOptions.Create(configuration.GetSection(EcosystemHostingOptions.SectionName).Get<EcosystemHostingOptions>()
                ?? new EcosystemHostingOptions()),
            MsOptions.Create(configuration.GetSection(EcosystemPortalOptions.SectionName).Get<EcosystemPortalOptions>()
                ?? new EcosystemPortalOptions()),
            MsOptions.Create(configuration.GetSection(EcosystemAdminOptions.SectionName).Get<EcosystemAdminOptions>()
                ?? new EcosystemAdminOptions()),
            MsOptions.Create(configuration.GetSection(EcosystemCommerceOptions.SectionName).Get<EcosystemCommerceOptions>()
                ?? new EcosystemCommerceOptions()),
            MsOptions.Create(configuration.GetSection(EcosystemEmailOptions.SectionName).Get<EcosystemEmailOptions>()
                ?? new EcosystemEmailOptions()),
            NullLogger<ProductionStartupValidator>.Instance);
    }

    private static IConfiguration BuildConfig(
        string connectionString,
        string portalKey,
        string adminKey,
        string commerceProvider,
        string stripeSecret,
        string stripeWebhook)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = connectionString,
                ["Ecosystem:Hosting:PublicApiOrigin"] = "https://api.umbfy.com",
                ["Ecosystem:Hosting:PublicPortalOrigin"] = "https://portal.umbfy.com",
                ["Ecosystem:Hosting:PublicAdminOrigin"] = "https://admin.umbfy.com",
                ["Ecosystem:Hosting:CommerceEnabled"] = "true",
                ["Ecosystem:Portal:JwtSigningKey"] = portalKey,
                ["Ecosystem:Portal:PublicPortalBaseUrl"] = "https://portal.umbfy.com",
                ["Ecosystem:Portal:EnableDemoSeed"] = "false",
                ["Ecosystem:Admin:JwtSigningKey"] = adminKey,
                ["Ecosystem:Admin:EnableDemoOperatorSeed"] = "false",
                ["Ecosystem:Commerce:Provider"] = commerceProvider,
                ["Ecosystem:Commerce:StripeSecretKey"] = stripeSecret,
                ["Ecosystem:Commerce:StripeWebhookSecret"] = stripeWebhook,
                ["Ecosystem:Commerce:EnableDemoCatalogSeed"] = "false",
                ["Ecosystem:Email:Provider"] = "",
            })
            .Build();
    }

    private sealed class HostEnvironmentStub : IHostEnvironment
    {
        public HostEnvironmentStub(string environmentName) => EnvironmentName = environmentName;

        public string EnvironmentName { get; set; }

        public string ApplicationName { get; set; } = "tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}

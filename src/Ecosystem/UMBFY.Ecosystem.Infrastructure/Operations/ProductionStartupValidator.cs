using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

public sealed class ProductionStartupValidator
{
    private static readonly Regex DemoSecretPattern = new(
        @"dev[-_ ]?only|change[-_ ]?me|password|secret123|demo[-_ ]?key|test[-_ ]?key",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly EcosystemHostingOptions _hosting;
    private readonly EcosystemPortalOptions _portal;
    private readonly EcosystemAdminOptions _admin;
    private readonly EcosystemCommerceOptions _commerce;
    private readonly EcosystemEmailOptions _email;
    private readonly ILogger<ProductionStartupValidator> _logger;

    public ProductionStartupValidator(
        IConfiguration configuration,
        IHostEnvironment environment,
        IOptions<EcosystemHostingOptions> hosting,
        IOptions<EcosystemPortalOptions> portal,
        IOptions<EcosystemAdminOptions> admin,
        IOptions<EcosystemCommerceOptions> commerce,
        IOptions<EcosystemEmailOptions> email,
        ILogger<ProductionStartupValidator> logger)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _hosting = hosting?.Value ?? throw new ArgumentNullException(nameof(hosting));
        _portal = portal?.Value ?? throw new ArgumentNullException(nameof(portal));
        _admin = admin?.Value ?? throw new ArgumentNullException(nameof(admin));
        _commerce = commerce?.Value ?? throw new ArgumentNullException(nameof(commerce));
        _email = email?.Value ?? throw new ArgumentNullException(nameof(email));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public ProductionStartupReport Validate()
    {
        var report = new ProductionStartupReport();
        bool isProduction = _environment.IsProduction();

        string? connectionString = _configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            report.AddRequired("Database", "missing", fatal: isProduction);
        }
        else if (isProduction && LooksLikeLocalSqlite(connectionString))
        {
            report.AddRequired("Database", "development SQLite connection rejected in Production", fatal: true);
        }
        else
        {
            report.AddRequired("Database", "configured", fatal: false);
        }

        ValidateSigningKey(report, "Portal identity", _portal.JwtSigningKey, isProduction);
        ValidateSigningKey(report, "Admin identity", _admin.JwtSigningKey, isProduction);

        if (isProduction)
        {
            ValidatePublicOrigin(report, "Public API origin", _hosting.PublicApiOrigin, required: true);
            string portalOrigin = FirstNonEmpty(_hosting.PublicPortalOrigin, _portal.PublicPortalBaseUrl);
            ValidatePublicOrigin(report, "Public portal origin", portalOrigin, required: true);
            if (!string.IsNullOrWhiteSpace(_hosting.PublicAdminOrigin))
            {
                ValidatePublicOrigin(report, "Public admin origin", _hosting.PublicAdminOrigin, required: false);
            }
        }
        else
        {
            report.AddOptional(
                "Public API origin",
                string.IsNullOrWhiteSpace(_hosting.PublicApiOrigin) ? "not set (non-production)" : "configured");
        }

        string provider = string.IsNullOrWhiteSpace(_commerce.Provider) ? "Test" : _commerce.Provider.Trim();
        if (_hosting.CommerceEnabled)
        {
            if (isProduction && provider.Equals("Test", StringComparison.OrdinalIgnoreCase))
            {
                report.AddRequired(
                    "Payment provider",
                    "Test provider rejected when commerce is enabled in Production",
                    fatal: true);
            }
            else if (provider.Equals("Stripe", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(_commerce.StripeSecretKey)
                    || string.IsNullOrWhiteSpace(_commerce.StripeWebhookSecret))
                {
                    report.AddRequired("Payment provider", "Stripe secrets missing", fatal: isProduction);
                }
                else if (isProduction
                    && (LooksLikeDemoSecret(_commerce.StripeSecretKey)
                        || LooksLikeDemoSecret(_commerce.StripeWebhookSecret)))
                {
                    report.AddRequired("Payment provider", "demo Stripe secrets rejected in Production", fatal: true);
                }
                else
                {
                    report.AddRequired("Payment provider", "Stripe", fatal: false);
                    report.AddRequired("Webhook verification", "configured", fatal: false);
                }
            }
            else
            {
                report.AddRequired("Payment provider", provider, fatal: false);
                report.AddRequired(
                    "Webhook verification",
                    string.IsNullOrWhiteSpace(_commerce.TestWebhookSecret)
                        ? "missing test webhook secret"
                        : "configured",
                    fatal: false);
            }
        }
        else
        {
            report.AddDegraded("Payment provider", $"{provider} (commerce disabled)");
        }

        if (string.IsNullOrWhiteSpace(_email.Provider))
        {
            report.AddDegraded("Email", "not configured");
        }
        else if (isProduction && _email.Provider.Equals("Development", StringComparison.OrdinalIgnoreCase))
        {
            report.AddDegraded("Email", "Development provider not suitable for Production mail delivery");
        }
        else
        {
            report.AddOptional("Email", _email.Provider);
        }

        if (_portal.EnableDemoSeed && isProduction)
        {
            report.AddRequired("Portal demo seed", "must be disabled in Production", fatal: true);
        }

        if (_admin.EnableDemoOperatorSeed && isProduction)
        {
            report.AddRequired("Admin demo seed", "must be disabled in Production", fatal: true);
        }

        if (_commerce.EnableDemoCatalogSeed && isProduction)
        {
            report.AddRequired("Commerce demo seed", "must be disabled in Production", fatal: true);
        }

        // Licence signing: private keys belong in Azure Key Vault, never in configuration on a production server.
        IConfigurationSection signing = _configuration.GetSection(EcosystemLicenceSigningOptions.SectionName);
        bool hasPrivateKey = !string.IsNullOrWhiteSpace(signing["PrivateKeyPem"]) || !string.IsNullOrWhiteSpace(signing["PrivateKeyFile"]);
        if (isProduction && hasPrivateKey)
        {
            report.AddRequired("Licence signing", "a private key in configuration is refused in Production; use KeyVaultKeyId", fatal: true);
        }
        else if (!string.IsNullOrWhiteSpace(signing["KeyVaultKeyId"]))
        {
            report.AddOptional("Licence signing", "Azure Key Vault");
        }
        else
        {
            report.AddOptional("Licence signing", hasPrivateKey ? "development key" : "not configured (Admin cannot issue offline licence keys)");
        }

        report.AddOptional(
            "Migrations on startup",
            _hosting.ApplyMigrationsOnStartup
                ? "enabled"
                : "disabled (external migrate step expected)");

        foreach (string line in report.FormatSummaryLines())
        {
            _logger.LogInformation("Startup validation: {Line}", line);
        }

        if (report.FatalErrors.Count > 0)
        {
            string message = string.Join("; ", report.FatalErrors);
            _logger.LogCritical("Production startup validation failed: {Errors}", message);
            throw new InvalidOperationException("Production startup validation failed: " + message);
        }

        return report;
    }

    private static void ValidateSigningKey(
        ProductionStartupReport report,
        string name,
        string key,
        bool isProduction)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            report.AddRequired(name, "signing key missing or shorter than 32 characters", fatal: isProduction);
            return;
        }

        if (isProduction && LooksLikeDemoSecret(key))
        {
            report.AddRequired(name, "development/demo signing key rejected in Production", fatal: true);
            return;
        }

        report.AddRequired(name, "configured", fatal: false);
    }

    private static void ValidatePublicOrigin(
        ProductionStartupReport report,
        string name,
        string origin,
        bool required)
    {
        if (string.IsNullOrWhiteSpace(origin))
        {
            report.AddRequired(name, "missing", fatal: required);
            return;
        }

        if (IsLocalOrigin(origin) || !IsHttpsOrigin(origin))
        {
            report.AddRequired(name, "must be non-localhost https in Production", fatal: required);
            return;
        }

        report.AddRequired(name, "configured", fatal: false);
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? string.Empty;

    private static bool LooksLikeLocalSqlite(string connectionString) =>
        connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase)
        && (connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains("Filename=", StringComparison.OrdinalIgnoreCase))
        && !connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase)
        && !connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeDemoSecret(string value) => DemoSecretPattern.IsMatch(value);

    private static bool IsLocalOrigin(string origin) =>
        origin.Contains("localhost", StringComparison.OrdinalIgnoreCase)
        || origin.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
        || origin.Contains("0.0.0.0", StringComparison.OrdinalIgnoreCase);

    private static bool IsHttpsOrigin(string origin) =>
        origin.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

public sealed class ProductionStartupReport
{
    private readonly List<string> _lines = [];

    public List<string> FatalErrors { get; } = [];

    public void AddRequired(string name, string status, bool fatal)
    {
        _lines.Add($"{name}: {status}");
        if (fatal)
        {
            FatalErrors.Add($"{name}: {status}");
        }
    }

    public void AddOptional(string name, string status) => _lines.Add($"{name}: {status}");

    public void AddDegraded(string name, string status) => _lines.Add($"{name}: {status} (degraded)");

    public IReadOnlyList<string> FormatSummaryLines() => _lines;

    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (string line in _lines)
        {
            sb.AppendLine(line);
        }

        return sb.ToString();
    }
}

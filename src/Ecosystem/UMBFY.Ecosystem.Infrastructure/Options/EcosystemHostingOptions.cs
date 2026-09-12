namespace UMBFY.Ecosystem.Infrastructure.Options;

public sealed class EcosystemHostingOptions
{
    public const string SectionName = "Ecosystem:Hosting";

    /// <summary>
    /// When true, EF migrations run during API startup before readiness.
    /// Production may disable this and apply migrations as a separate deploy step.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; set; } = true;

    /// <summary>Public API origin, e.g. https://api.umbfy.com</summary>
    public string PublicApiOrigin { get; set; } = string.Empty;

    /// <summary>Public Customer Portal origin, e.g. https://portal.umbfy.com</summary>
    public string PublicPortalOrigin { get; set; } = string.Empty;

    /// <summary>Public Admin Portal origin, e.g. https://admin.umbfy.com</summary>
    public string PublicAdminOrigin { get; set; } = string.Empty;

    /// <summary>Trusted reverse-proxy IPs (empty = none trusted).</summary>
    public string[] TrustedProxyAddresses { get; set; } = [];

    /// <summary>Explicit CORS origins for browser clients that call the API directly.</summary>
    public string[] CorsAllowedOrigins { get; set; } = [];

    /// <summary>When true and Provider=Stripe, Stripe secrets are required.</summary>
    public bool CommerceEnabled { get; set; } = true;

    public int OutboxMaxAttempts { get; set; } = 8;

    public int OutboxStuckMinutes { get; set; } = 30;

    public int AlertCooldownMinutes { get; set; } = 15;

    public string BackupDirectory { get; set; } = "Data/backups";

    public int BackupRetentionDays { get; set; } = 14;

    /// <summary>Optional build metadata (set by CI).</summary>
    public string? BuildVersion { get; set; }

    public string? BuildCommitSha { get; set; }

    public string? BuildTimeUtc { get; set; }
}

namespace UMBFY.Umbraco.Shared.Ecosystem;

/// <summary>Optional remote Ecosystem client options. Disabled by default.</summary>
public sealed class UmbfyEcosystemOptions
{
    public const string SectionName = "UMBFY:Ecosystem";

    /// <summary>When false (default), only local persistence is used.</summary>
    public bool Enabled { get; set; }

    /// <summary>Optional HTTPS base URL for remote submission.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Public Customer Portal origin used for Hub deep links (licenses, updates, support).
    /// Must be an absolute https URL in production. Never derived from request Host headers.
    /// </summary>
    public string? PublicPortalBaseUrl { get; set; }

    /// <summary>Bounded HTTP timeout in seconds. Default 15.</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Remote installation id after registration.</summary>
    public Guid? InstallationId { get; set; }

    /// <summary>Public installation key used for auth headers.</summary>
    public Guid? InstallationKey { get; set; }

    /// <summary>Installation credential (secret). Prefer ecosystem-install.json over appsettings.</summary>
    public string? Credential { get; set; }

    /// <summary>Remote organization id after registration.</summary>
    public Guid? OrganizationId { get; set; }

    /// <summary>
    /// Bounded cache TTL (minutes) for installation update evaluations. Default 180 (3 hours).
    /// </summary>
    public int UpdateCacheMinutes { get; set; } = 180;

    /// <summary>
    /// Interval (hours) between Hub → Ecosystem heartbeats that report installed package versions.
    /// Default 6. Minimum effective interval is 1 hour.
    /// </summary>
    public int HeartbeatIntervalHours { get; set; } = 6;

    /// <summary>
    /// Bounded cache TTL (minutes) for installation license evaluations. Default 15, so plan changes, suspensions
    /// and new assignments reach a site within about a quarter of an hour (one small request per package).
    /// Refresh is async; never block Umbraco boot with a synchronous remote call.
    /// </summary>
    public int LicenseCacheMinutes { get; set; } = 15;

    /// <summary>
    /// Bounded offline window (hours) where a previously validated usable license remains usable
    /// when Ecosystem is unreachable. Default 72. Past this window → Unavailable/Expired.
    /// </summary>
    public int LicenseOfflineWindowHours { get; set; } = 72;
}

namespace UMBFY.Ecosystem.Infrastructure.Options;

public sealed class EcosystemAdminOptions
{
    public const string SectionName = "Ecosystem:Admin";

    public string JwtSigningKey { get; set; } = string.Empty;

    public string JwtIssuer { get; set; } = "umbfy-ecosystem";

    public string JwtAudience { get; set; } = "umbfy-admin";

    public int AccessTokenMinutes { get; set; } = 20;

    public int RefreshTokenDays { get; set; } = 1;

    public int MaxFailedLoginAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    /// <summary>Minutes without check-in before an installation is Stale.</summary>
    public int InstallationStaleMinutes { get; set; } = 360;

    /// <summary>Minutes without check-in before an installation is Offline.</summary>
    public int InstallationOfflineMinutes { get; set; } = 1440;

    public bool EnableDemoOperatorSeed { get; set; }

    /// <summary>
    /// Email of the first SuperAdmin operator, provisioned on startup when the operator table is empty.
    /// This is the only supported way to bootstrap Admin access in Production; the demo seeder never runs there.
    /// Leave empty once the first operator exists.
    /// </summary>
    public string BootstrapOperatorEmail { get; set; } = string.Empty;

    /// <summary>Password for <see cref="BootstrapOperatorEmail"/>. Supply via secret store, never appsettings.</summary>
    public string BootstrapOperatorPassword { get; set; } = string.Empty;

    public string BootstrapOperatorDisplayName { get; set; } = "UMBFY Operations";
}

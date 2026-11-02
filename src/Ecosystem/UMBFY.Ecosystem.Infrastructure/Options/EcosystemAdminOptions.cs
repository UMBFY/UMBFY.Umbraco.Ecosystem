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
}

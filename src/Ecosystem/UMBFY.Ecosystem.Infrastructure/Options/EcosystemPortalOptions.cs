namespace UMBFY.Ecosystem.Infrastructure.Options;

public sealed class EcosystemPortalOptions
{
    public const string SectionName = "Ecosystem:Portal";

    /// <summary>Symmetric JWT signing key (dev default only in appsettings.Development.json).</summary>
    public string JwtSigningKey { get; set; } = string.Empty;

    public string JwtIssuer { get; set; } = "umbfy-ecosystem";

    public string JwtAudience { get; set; } = "umbfy-portal";

    public int AccessTokenMinutes { get; set; } = 480;
}

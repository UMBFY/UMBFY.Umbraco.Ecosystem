namespace UMBFY.Umbraco.ContentStudio.Ai;

/// <summary>
/// Deployment-owned AI connection settings (<c>UMBFY:ContentStudio:Ai</c>). None of these are editable from the
/// backoffice: a backoffice administrator cannot widen egress or bypass the key-ring gate. Defaults fail closed.
/// </summary>
public sealed class ContentStudioAiOptions
{
    public const string SectionName = "UMBFY:ContentStudio:Ai";

    /// <summary>
    /// Operator attestation that the ASP.NET Core Data Protection key ring is persisted to durable storage shared by
    /// every node with the same application name. Without it no credential is accepted or used.
    /// </summary>
    public bool DurableKeyRingAttested { get; set; }

    /// <summary>
    /// Optional application discriminator the operator expects every node to share. Informational: it is mixed into the
    /// key-ring fingerprint so a mismatch between nodes is visible in diagnostics.
    /// </summary>
    public string? ApplicationName { get; set; }

    /// <summary>
    /// Permitted outbound provider hosts (<c>api.example.com</c>, <c>*.example.com</c> or <c>host:port</c>).
    /// The fixed host of an installed provider package needs no entry, see <see cref="AllowProviderPackageHosts"/>.
    /// </summary>
    public string[] AllowedOutboundHosts { get; set; } = [];

    /// <summary>
    /// Let an installed provider package call the fixed public host of its own service (HTTPS, port 443). When this is
    /// off, only <see cref="AllowedOutboundHosts"/> counts.
    /// </summary>
    public bool AllowProviderPackageHosts { get; set; } = true;

    /// <summary>Permit endpoints resolving to RFC 1918 / unique-local addresses (still subject to the allowlist).</summary>
    public bool AllowPrivateNetworkEndpoints { get; set; }

    /// <summary>
    /// Permit loopback endpoints (self-hosted local models). Only loopback is unlocked; the host must still be
    /// allowlisted. HTTP is accepted only for loopback endpoints when this is enabled.
    /// </summary>
    public bool AllowLocalOllamaEndpoints { get; set; }

    public int MaxResponseBytes { get; set; } = 2_000_000;

    /// <summary>
    /// HTTP timeout for one outbound AI call. Keep it at or above the jobs section's <c>RequestTimeoutSeconds</c>,
    /// otherwise long generations are cut off here first.
    /// </summary>
    public int RequestTimeoutSeconds { get; set; } = 120;

    /// <summary>Consent policy text version users acknowledge. A change invalidates every recorded consent.</summary>
    public string ConsentPolicyVersion { get; set; } = ContentStudioAiConstants.ConsentPolicyVersion;

    public int ConnectionAuditRetentionDays { get; set; } = 365;

    /// <summary>Enables provider-independent OAuth foundation services (not Settings advertising).</summary>
    public bool OAuthFoundationEnabled { get; set; }

    /// <summary>When false, Settings DTOs must not list OAuth modes (default).</summary>
    public bool AdvertiseOAuthInSettings { get; set; }

    /// <summary>
    /// Product gate: official commercial account-authorization integration is implemented and approved for Settings.
    /// Foundation/advertise flags alone never make Sign in with ChatGPT operational.
    /// </summary>
    public bool OfficialAccountAuthorizationApproved { get; set; }

    /// <summary>Permits <c>http://127.0.0.1</c> redirect URIs for integration tests.</summary>
    public bool AllowLoopbackOAuthRedirects { get; set; }

    /// <summary>Lifetime of in-flight OAuth authorization transactions.</summary>
    public TimeSpan OAuthTransactionLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Deployment-owned OAuth provider registrations (never accepted from browser begin requests).</summary>
    public AiOAuthProviderRegistration[] OAuthProviders { get; set; } = [];

    /// <summary>Clock skew applied when validating OIDC ID tokens.</summary>
    public TimeSpan OidcClockSkew { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>OAuth refresh lease duration while a token refresh is in flight.</summary>
    public TimeSpan OAuthRefreshLeaseDuration { get; set; } = TimeSpan.FromMinutes(2);
}

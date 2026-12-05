namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>
/// Credential material for a resolved connection. Prefer typed materials over a single opaque string so future
/// OAuth / managed-identity flows do not force a breaking redesign. Secrets must never appear in descriptors,
/// logs, Management API responses or exports.
/// </summary>
public abstract record AiCredentialMaterial
{
    public abstract AiAuthenticationMode Mode { get; }
}

/// <summary>API key supplied in a provider-declared header (or equivalent).</summary>
public sealed record AiApiKeyCredential(string Value) : AiCredentialMaterial
{
    public override AiAuthenticationMode Mode => AiAuthenticationMode.ApiKeyHeader;

    /// <inheritdoc />
    public override string ToString() => "AiApiKeyCredential(redacted)";
}

/// <summary>Bearer access token (static or short-lived). Not an OAuth transaction by itself.</summary>
public sealed record AiBearerTokenCredential(string Value) : AiCredentialMaterial
{
    public override AiAuthenticationMode Mode => AiAuthenticationMode.BearerToken;

    /// <inheritdoc />
    public override string ToString() => "AiBearerTokenCredential(redacted)";
}

/// <summary>Trusted local / loopback endpoint with no cloud credential (e.g. self-hosted Ollama).</summary>
public sealed record AiTrustedLocalEndpointCredential(string Endpoint) : AiCredentialMaterial
{
    public override AiAuthenticationMode Mode => AiAuthenticationMode.TrustedLocalEndpoint;

    /// <inheritdoc />
    public override string ToString() => "AiTrustedLocalEndpointCredential(redacted)";
}

/// <summary>
/// Reserved for future OAuth / enterprise authentication packages. Core must not treat presence of this type as an
/// implemented login flow until a provider declares and implements the matching capability.
/// </summary>
public sealed record AiReservedAuthenticationMaterial(
    AiAuthenticationMode AuthenticationMode,
    IReadOnlyDictionary<string, string> Claims) : AiCredentialMaterial
{
    public override AiAuthenticationMode Mode => AuthenticationMode;

    /// <inheritdoc />
    public override string ToString() => $"AiReservedAuthenticationMaterial({AuthenticationMode})";
}

/// <summary>
/// Declares which authentication modes are safe to advertise in Settings UI for the current Content Studio release.
/// Modes outside this set may appear on descriptors for forward-compat but must not be selectable until implemented.
/// </summary>
public static class AiImplementedAuthenticationModes
{
    /// <summary>
    /// Initial release surface after OD-04/OD-05 acceptance: API key, bearer token, and explicitly authorised
    /// trusted local endpoints. OAuth / Managed Identity / WIF remain reserved.
    /// </summary>
    public static IReadOnlyList<AiAuthenticationMode> ForConnectionConfiguration { get; } =
    [
        AiAuthenticationMode.None,
        AiAuthenticationMode.ApiKeyHeader,
        AiAuthenticationMode.BearerToken,
        AiAuthenticationMode.TrustedLocalEndpoint,
    ];

    public static bool IsImplementedForConnectionConfiguration(AiAuthenticationMode mode) =>
        ForConnectionConfiguration.Contains(mode);

    /// <summary>
    /// Authentication modes supported by the provider-independent OAuth foundation (M3.8B). Not advertised in Settings
    /// until <c>AdvertiseOAuthInSettings</c> is enabled by product policy.
    /// </summary>
    public static IReadOnlyList<AiAuthenticationMode> ForFoundationInfrastructure { get; } =
    [
        AiAuthenticationMode.OAuthAuthorizationCodePkce,
    ];

    public static bool IsSupportedByFoundation(AiAuthenticationMode mode) =>
        ForFoundationInfrastructure.Contains(mode);
}

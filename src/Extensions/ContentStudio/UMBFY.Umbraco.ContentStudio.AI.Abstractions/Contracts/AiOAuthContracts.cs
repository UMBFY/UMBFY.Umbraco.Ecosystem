namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>Non-secret OAuth connection lifecycle state stored with protected credential material.</summary>
public enum AiOAuthConnectionStatus
{
    Connecting = 0,
    Connected = 1,
    IdentityConnectedPlanNotAuthorized = 2,
    AccountNotEligible = 3,
    AuthorizationDeclined = 4,
    TokenExpired = 5,
    ReauthorizationRequired = 6,
    UsageLimitReached = 7,
    Disconnected = 8,
    ProviderUnavailable = 9,
}

/// <summary>
/// OAuth authorization-code + PKCE credential material. Tokens are Data Protection–protected in core; never log or
/// return secret fields from APIs.
/// </summary>
public sealed record AiOAuthCredentialMaterial(
    string AccessToken,
    string? RefreshToken,
    DateTimeOffset? AccessTokenExpiresAt,
    string ProviderAccountId,
    IReadOnlyList<string> GrantedScopes,
    AiOAuthConnectionStatus Status,
    bool PlanUsageAuthorized,
    int TokenRevision) : AiCredentialMaterial
{
    public override AiAuthenticationMode Mode => AiAuthenticationMode.OAuthAuthorizationCodePkce;

    /// <inheritdoc />
    public override string ToString() => "AiOAuthCredentialMaterial(redacted)";
}
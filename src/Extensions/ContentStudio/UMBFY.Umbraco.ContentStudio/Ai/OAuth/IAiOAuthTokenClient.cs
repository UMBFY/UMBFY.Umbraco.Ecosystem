using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public sealed record AiOAuthTokenExchangeRequest(
    string TokenEndpoint,
    string ClientId,
    string RedirectUri,
    string Code,
    string CodeVerifier);

public sealed record AiOAuthTokenRefreshRequest(
    string TokenEndpoint,
    string ClientId,
    string RefreshToken);

public sealed record AiOAuthTokenRevokeRequest(
    string? RevocationEndpoint,
    string ClientId,
    string Token);

public sealed record AiOAuthTokenResponse(
    string AccessToken,
    string? RefreshToken,
    DateTimeOffset? AccessTokenExpiresAt,
    string? IdToken,
    string ProviderAccountId,
    IReadOnlyList<string> GrantedScopes,
    AiOAuthConnectionStatus Status,
    bool PlanUsageAuthorized)
{
    public override string ToString() => "AiOAuthTokenResponse(redacted)";
}

public interface IAiOAuthTokenClient
{
    Task<AiOAuthTokenResponse> ExchangeCodeAsync(AiOAuthTokenExchangeRequest request, CancellationToken cancellationToken = default);

    Task<AiOAuthTokenResponse> RefreshAsync(AiOAuthTokenRefreshRequest request, CancellationToken cancellationToken = default);

    Task RevokeAsync(AiOAuthTokenRevokeRequest request, CancellationToken cancellationToken = default);
}
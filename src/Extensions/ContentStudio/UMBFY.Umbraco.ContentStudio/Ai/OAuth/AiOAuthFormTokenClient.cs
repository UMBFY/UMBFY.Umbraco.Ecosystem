using System.Text.Json;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

/// <summary>Form-encoded OAuth token endpoint client routed through the guarded egress pipeline (no credential on the wire).</summary>
public sealed class AiOAuthFormTokenClient : IAiOAuthTokenClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IAiOutboundHttpGateway _gateway;
    private readonly AiOutboundEndpointValidator _endpoints;
    private readonly ILogger<AiOAuthFormTokenClient> _logger;

    public AiOAuthFormTokenClient(
        IAiOutboundHttpGateway gateway,
        AiOutboundEndpointValidator endpoints,
        ILogger<AiOAuthFormTokenClient> logger)
    {
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        _endpoints = endpoints ?? throw new ArgumentNullException(nameof(endpoints));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AiOAuthTokenResponse> ExchangeCodeAsync(
        AiOAuthTokenExchangeRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = request.ClientId,
            ["code"] = request.Code,
            ["redirect_uri"] = request.RedirectUri,
            ["code_verifier"] = request.CodeVerifier,
        };
        return await PostTokenAsync(request.TokenEndpoint, form, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AiOAuthTokenResponse> RefreshAsync(
        AiOAuthTokenRefreshRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = request.ClientId,
            ["refresh_token"] = request.RefreshToken,
        };
        return await PostTokenAsync(request.TokenEndpoint, form, cancellationToken).ConfigureAwait(false);
    }

    public Task RevokeAsync(AiOAuthTokenRevokeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.RevocationEndpoint))
            return Task.CompletedTask;

        return PostRevokeAsync(request, cancellationToken);
    }

    private async Task<AiOAuthTokenResponse> PostTokenAsync(
        string tokenEndpoint,
        Dictionary<string, string> form,
        CancellationToken cancellationToken)
    {
        AiEndpointValidationResult endpoint = _endpoints.ValidateEndpoint(tokenEndpoint);
        if (!endpoint.IsValid)
            throw new AiOAuthAuthorizationException(endpoint.Error ?? "Token endpoint is blocked.");

        string body = string.Join(
            '&',
            form.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
        try
        {
            AiOutboundResponse response = await _gateway.SendAsync(
                    new AiOutboundRequest(
                        HttpMethod.Post,
                        endpoint.Endpoint!,
                        body,
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["Content-Type"] = "application/x-www-form-urlencoded",
                        }),
                    cancellationToken)
                .ConfigureAwait(false);
            return ParseTokenResponse(response.Body);
        }
        catch (AiOutboundRequestException ex)
        {
            // Never log provider response bodies — they may contain tokens or codes.
            _logger.LogWarning("OAuth token request failed ({Kind}).", ex.Kind);
            throw new AiOAuthAuthorizationException("The provider token endpoint rejected the request.");
        }
    }

    private async Task PostRevokeAsync(AiOAuthTokenRevokeRequest request, CancellationToken cancellationToken)
    {
        AiEndpointValidationResult endpoint = _endpoints.ValidateEndpoint(request.RevocationEndpoint!);
        if (!endpoint.IsValid)
            return;

        string body = $"token={Uri.EscapeDataString(request.Token)}&client_id={Uri.EscapeDataString(request.ClientId)}";
        try
        {
            await _gateway.SendAsync(
                    new AiOutboundRequest(
                        HttpMethod.Post,
                        endpoint.Endpoint!,
                        body,
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["Content-Type"] = "application/x-www-form-urlencoded",
                        }),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AiOutboundRequestException ex)
        {
            _logger.LogDebug("OAuth revoke request failed ({Kind}).", ex.Kind);
        }
    }

    private static AiOAuthTokenResponse ParseTokenResponse(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        string accessToken = root.TryGetProperty("access_token", out JsonElement at) ? at.GetString() ?? string.Empty : string.Empty;
        if (accessToken.Length == 0)
            throw new AiOAuthAuthorizationException("The provider did not return an access token.");

        string? refresh = root.TryGetProperty("refresh_token", out JsonElement rt) ? rt.GetString() : null;
        DateTimeOffset? expires = null;
        if (root.TryGetProperty("expires_in", out JsonElement exp) && exp.TryGetInt32(out int seconds))
            expires = DateTimeOffset.UtcNow.AddSeconds(seconds);

        string? idToken = root.TryGetProperty("id_token", out JsonElement id) ? id.GetString() : null;
        string accountId = root.TryGetProperty("provider_account_id", out JsonElement pa)
            ? pa.GetString() ?? "unknown"
            : "unknown";
        IReadOnlyList<string> scopes = [];
        if (root.TryGetProperty("scope", out JsonElement scopeEl))
        {
            string? scopeValue = scopeEl.GetString();
            if (!string.IsNullOrWhiteSpace(scopeValue))
                scopes = scopeValue.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        return new AiOAuthTokenResponse(
            accessToken,
            refresh,
            expires,
            idToken,
            accountId,
            scopes,
            AiOAuthConnectionStatus.Connected,
            PlanUsageAuthorized: false);
    }
}
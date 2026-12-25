using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public sealed class AiOAuthRegistrationResolver
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly AiOutboundEndpointValidator _endpoints;
    private readonly IAiOidcConfigurationManager _oidcConfiguration;

    public AiOAuthRegistrationResolver(
        IOptionsMonitor<ContentStudioAiOptions> options,
        AiOutboundEndpointValidator endpoints,
        IAiOidcConfigurationManager oidcConfiguration)
    {
        _options = options;
        _endpoints = endpoints;
        _oidcConfiguration = oidcConfiguration;
    }

    public async Task<ResolvedOAuthProvider> ResolveForBeginAsync(
        AiOAuthBeginRequest request,
        CancellationToken cancellationToken)
    {
        AiOAuthProviderRegistration registration = FindRegistration(request.ProviderId);
        ValidateRedirectUri(request.RedirectUri, registration);

        string clientId = registration.ClientId.Trim();
        string issuer = registration.ExpectedIssuer.Trim();
        string authorizationEndpoint;
        string tokenEndpoint;
        string? jwksUri = registration.JwksUri;
        string? revocationEndpoint = registration.RevocationEndpoint;
        string metadataAddress;

        if (!string.IsNullOrWhiteSpace(registration.AuthorizationEndpoint)
            && !string.IsNullOrWhiteSpace(registration.TokenEndpoint))
        {
            authorizationEndpoint = registration.AuthorizationEndpoint.Trim();
            tokenEndpoint = registration.TokenEndpoint.Trim();
            metadataAddress = ResolveMetadataAddress(registration, jwksUri);
        }
        else if (!string.IsNullOrWhiteSpace(registration.Authority))
        {
            metadataAddress = BuildMetadataAddress(registration.Authority);
            var configuration = await _oidcConfiguration
                .GetConfigurationAsync(metadataAddress, cancellationToken)
                .ConfigureAwait(false);
            authorizationEndpoint = configuration.AuthorizationEndpoint;
            tokenEndpoint = configuration.TokenEndpoint;
            jwksUri ??= configuration.JwksUri;
            if (string.IsNullOrWhiteSpace(issuer))
                issuer = configuration.Issuer;
        }
        else
        {
            throw new AiOAuthAuthorizationException("OAuth provider endpoints are not configured.");
        }

        if (string.IsNullOrWhiteSpace(issuer))
            throw new AiOAuthAuthorizationException("OAuth issuer is not configured.");

        ValidateEndpoint(authorizationEndpoint);
        ValidateEndpoint(tokenEndpoint);
        if (!string.IsNullOrWhiteSpace(jwksUri))
            ValidateEndpoint(jwksUri);
        if (!string.IsNullOrWhiteSpace(revocationEndpoint))
            ValidateEndpoint(revocationEndpoint);

        string endpointBaseUrl = ResolveApiBaseUrl(request.EndpointBaseUrl, registration);
        ValidateEndpoint(endpointBaseUrl);

        IReadOnlyList<string> scopes = registration.Scopes.Length > 0
            ? registration.Scopes
            : ["openid"];

        return new ResolvedOAuthProvider(
            registration,
            clientId,
            issuer,
            authorizationEndpoint,
            tokenEndpoint,
            jwksUri,
            revocationEndpoint,
            metadataAddress,
            endpointBaseUrl,
            scopes,
            registration.RequireIdToken);
    }

    public AiOAuthProviderRegistration FindRegistration(string providerId)
    {
        AiOAuthProviderRegistration? registration = _options.CurrentValue.OAuthProviders
            .FirstOrDefault(p => string.Equals(p.ProviderId, providerId, StringComparison.OrdinalIgnoreCase));
        if (registration is null)
            throw new AiOAuthAuthorizationException("The OAuth provider is not registered on this installation.");
        return registration;
    }

    private void ValidateRedirectUri(string redirectUri, AiOAuthProviderRegistration registration)
    {
        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out Uri? uri))
            throw new AiOAuthAuthorizationException("RedirectUri must be absolute.");

        string normalized = uri.ToString();
        bool registered = registration.RedirectUris.Any(r =>
            string.Equals(r.Trim(), normalized, StringComparison.OrdinalIgnoreCase));
        if (registered)
            return;

        ContentStudioAiOptions options = _options.CurrentValue;
        if (options.AllowLoopbackOAuthRedirects
            && string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && uri.Host is "127.0.0.1" or "localhost")
        {
            return;
        }

        throw new AiOAuthAuthorizationException("RedirectUri is not registered for this provider.");
    }

    private string ResolveApiBaseUrl(string? requested, AiOAuthProviderRegistration registration)
    {
        if (!string.IsNullOrWhiteSpace(requested))
            return requested.Trim();
        if (!string.IsNullOrWhiteSpace(registration.ApiBaseUrl))
            return registration.ApiBaseUrl.Trim();
        throw new AiOAuthAuthorizationException("An API endpoint is required for this OAuth provider.");
    }

    private void ValidateEndpoint(string endpoint)
    {
        AiEndpointValidationResult validation = _endpoints.ValidateEndpoint(endpoint);
        if (!validation.IsValid)
            throw new AiOAuthAuthorizationException(validation.Error ?? "OAuth endpoint is blocked.");
    }

    private static string BuildMetadataAddress(string authority)
    {
        string trimmed = authority.Trim().TrimEnd('/');
        return $"{trimmed}/.well-known/openid-configuration";
    }

    private static string ResolveMetadataAddress(AiOAuthProviderRegistration registration, string? jwksUri)
    {
        if (!string.IsNullOrWhiteSpace(registration.JwksUri))
            return registration.JwksUri.Trim();
        if (!string.IsNullOrWhiteSpace(registration.Authority))
            return BuildMetadataAddress(registration.Authority);
        if (!string.IsNullOrWhiteSpace(registration.TokenEndpoint))
        {
            Uri uri = new(registration.TokenEndpoint.Trim());
            return $"{uri.Scheme}://{uri.Authority}/.well-known/openid-configuration";
        }

        throw new AiOAuthAuthorizationException("OIDC metadata address could not be resolved.");
    }

    public sealed record ResolvedOAuthProvider(
        AiOAuthProviderRegistration Registration,
        string ClientId,
        string ExpectedIssuer,
        string AuthorizationEndpoint,
        string TokenEndpoint,
        string? JwksUri,
        string? RevocationEndpoint,
        string MetadataAddress,
        string EndpointBaseUrl,
        IReadOnlyList<string> Scopes,
        bool RequireIdToken);
}
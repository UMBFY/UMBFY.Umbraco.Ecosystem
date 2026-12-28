namespace UMBFY.Umbraco.ContentStudio.Ai;

public sealed class AiOAuthProviderRegistration
{
    public string ProviderId { get; set; } = "";

    public string ClientId { get; set; } = "";

    /// <summary>HTTPS OIDC discovery base URL (e.g. <c>https://issuer.example</c>).</summary>
    public string Authority { get; set; } = "";

    public string ExpectedIssuer { get; set; } = "";

    public string[] RedirectUris { get; set; } = [];

    public string[] Scopes { get; set; } = [];

    public string? AuthorizationEndpoint { get; set; }

    public string? TokenEndpoint { get; set; }

    public string? JwksUri { get; set; }

    public string? RevocationEndpoint { get; set; }

    /// <summary>Default API host for new connections when the begin request does not override the endpoint.</summary>
    public string? ApiBaseUrl { get; set; }

    public bool RequireIdToken { get; set; } = true;

    public bool SupportsPlanUsageAuthorization { get; set; }
}
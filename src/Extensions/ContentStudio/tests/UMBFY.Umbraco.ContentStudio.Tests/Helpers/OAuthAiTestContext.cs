using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.OAuth;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class OAuthAiTestContext
{
    public const string AuthEndpoint = "https://auth.provider.example/authorize";
    public const string TokenEndpoint = "https://api.provider.example/oauth/token";
    public const string ClientId = "client-test";
    public const string RedirectUri = "http://127.0.0.1/callback";
    public const string ExpectedIss = "https://issuer.example";

    public OAuthAiTestContext(FakeAiOAuthTokenClient tokenClient)
    {
        TokenClient = tokenClient;
        Core = new AiTestContext(
            configure: o =>
            {
                o.OAuthFoundationEnabled = true;
                o.AllowLoopbackOAuthRedirects = true;
                o.AllowedOutboundHosts = [AiTestContext.ProviderHost, "auth.provider.example"];
            },
            provider: new FakeAiProvider(oauthFoundation: true));
        OAuth = new AiOAuthAuthorizationService(
            Core.Store,
            Core.Connections,
            Core.Registry,
            Core.Protector,
            Core.KeyRing,
            Core.Validator,
            TokenClient,
            Core.DataProtection,
            Core.Options,
            NullLogger<AiOAuthAuthorizationService>.Instance);
    }

    public FakeAiOAuthTokenClient TokenClient { get; }

    public AiTestContext Core { get; }

    public InMemoryAiConnectionStore Store => Core.Store;

    public AiOAuthAuthorizationService OAuth { get; }

    public Task<AiConsentView> GrantConsentAsync(Guid connectionId, Guid site) => Core.GrantConsentAsync(connectionId, site);

    public AiOAuthBeginRequest BeginRequest(string name = "OAuth personal", Guid? site = null) =>
        new()
        {
            ProviderId = FakeAiProvider.Id,
            RedirectUri = RedirectUri,
            ClientId = ClientId,
            AuthorizationEndpoint = AuthEndpoint,
            TokenEndpoint = TokenEndpoint,
            Scopes = ["scope.a"],
            SiteScopeKey = site ?? Guid.Empty,
            DisplayName = name,
            EndpointBaseUrl = AiTestContext.Endpoint,
            ModelId = "model-a",
            ExpectedIss = ExpectedIss,
            ExpectedAud = ClientId,
        };
}
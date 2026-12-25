using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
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
    public const string MetadataAddress = "https://issuer.example/.well-known/openid-configuration";

    public OAuthAiTestContext(FakeAiOAuthTokenClient tokenClient)
    {
        Jwt = new OAuthJwtTestHelper();
        TokenClient = tokenClient;
        TokenClient.ConfigureSigning(Jwt);
        OidcConfiguration = new FakeAiOidcConfigurationManager(
            MetadataAddress,
            Jwt.CreateConfiguration(ExpectedIss));
        Core = new AiTestContext(
            configure: o =>
            {
                o.OAuthFoundationEnabled = true;
                o.AllowLoopbackOAuthRedirects = true;
                o.AllowedOutboundHosts = [AiTestContext.ProviderHost, "auth.provider.example", "issuer.example"];
                o.OAuthProviders =
                [
                    new AiOAuthProviderRegistration
                    {
                        ProviderId = FakeAiProvider.Id,
                        ClientId = ClientId,
                        AuthorizationEndpoint = AuthEndpoint,
                        TokenEndpoint = TokenEndpoint,
                        ExpectedIssuer = ExpectedIss,
                        RedirectUris = [RedirectUri],
                        Scopes = ["scope.a", "openid"],
                        ApiBaseUrl = AiTestContext.Endpoint,
                        RequireIdToken = true,
                        JwksUri = MetadataAddress,
                    },
                ];
            },
            provider: new FakeAiProvider(oauthFoundation: true));
        OidcValidator = new AiOidcTokenValidator(OidcConfiguration, Core.Options);
        RegistrationResolver = new AiOAuthRegistrationResolver(Core.Options, Core.Validator, OidcConfiguration);
        OAuth = new AiOAuthAuthorizationService(
            Core.Store,
            Core.Connections,
            Core.Registry,
            Core.Protector,
            Core.KeyRing,
            Core.Validator,
            TokenClient,
            OidcValidator,
            RegistrationResolver,
            Core.DataProtection,
            Core.Options,
            NullLogger<AiOAuthAuthorizationService>.Instance);
    }

    public OAuthJwtTestHelper Jwt { get; }

    public FakeAiOAuthTokenClient TokenClient { get; }

    public FakeAiOidcConfigurationManager OidcConfiguration { get; }

    public AiOidcTokenValidator OidcValidator { get; }

    public AiOAuthRegistrationResolver RegistrationResolver { get; }

    public AiTestContext Core { get; }

    public InMemoryAiConnectionStore Store => Core.Store;

    public AiOAuthAuthorizationService OAuth { get; }

    public Task<AiConsentView> GrantConsentAsync(Guid connectionId, Guid site) => Core.GrantConsentAsync(connectionId, site);

    public AiOAuthBeginRequest BeginRequest(string name = "OAuth personal", Guid? site = null) =>
        new()
        {
            ProviderId = FakeAiProvider.Id,
            RedirectUri = RedirectUri,
            SiteScopeKey = site ?? Guid.Empty,
            DisplayName = name,
            EndpointBaseUrl = AiTestContext.Endpoint,
            ModelId = "model-a",
        };
}
using System.Collections.Concurrent;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using UMBFY.Umbraco.ContentStudio.Ai.OAuth;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class FakeAiOidcConfigurationManager : IAiOidcConfigurationManager
{
    private readonly ConcurrentDictionary<string, OpenIdConnectConfiguration> _configurations = new(StringComparer.Ordinal);

    public FakeAiOidcConfigurationManager()
    {
    }

    public FakeAiOidcConfigurationManager(string metadataAddress, OpenIdConnectConfiguration configuration) =>
        Register(metadataAddress, configuration);

    public void Register(string metadataAddress, OpenIdConnectConfiguration configuration) =>
        _configurations[metadataAddress.Trim()] = configuration;

    public Task<OpenIdConnectConfiguration> GetConfigurationAsync(string metadataAddress, CancellationToken cancellationToken = default)
    {
        if (_configurations.TryGetValue(metadataAddress.Trim(), out OpenIdConnectConfiguration? configuration))
            return Task.FromResult(configuration);

        throw new AiOAuthAuthorizationException("Test OIDC metadata is not registered.");
    }
}
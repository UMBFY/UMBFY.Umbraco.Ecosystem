using System.Collections.Concurrent;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public sealed class AiOidcConfigurationManager : IAiOidcConfigurationManager
{
    private readonly AiOutboundEndpointValidator _endpoints;
    private readonly IAiOutboundHttpGateway _gateway;
    private readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> _managers = new(StringComparer.Ordinal);

    public AiOidcConfigurationManager(AiOutboundEndpointValidator endpoints, IAiOutboundHttpGateway gateway)
    {
        _endpoints = endpoints ?? throw new ArgumentNullException(nameof(endpoints));
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
    }

    public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(string metadataAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(metadataAddress))
            throw new AiOAuthAuthorizationException("OIDC metadata address is missing.");

        ConfigurationManager<OpenIdConnectConfiguration> manager = _managers.GetOrAdd(
            metadataAddress.Trim(),
            address => new ConfigurationManager<OpenIdConnectConfiguration>(
                address,
                new OpenIdConnectConfigurationRetriever(),
                new GuardedOidcDocumentRetriever(_endpoints, _gateway)));

        return await manager.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed class GuardedOidcDocumentRetriever : IDocumentRetriever
    {
        private readonly AiOutboundEndpointValidator _endpoints;
        private readonly IAiOutboundHttpGateway _gateway;

        public GuardedOidcDocumentRetriever(AiOutboundEndpointValidator endpoints, IAiOutboundHttpGateway gateway)
        {
            _endpoints = endpoints;
            _gateway = gateway;
        }

        public async Task<string> GetDocumentAsync(string address, CancellationToken cancel)
        {
            AiEndpointValidationResult validation = _endpoints.ValidateEndpoint(address);
            if (!validation.IsValid)
                throw new AiOAuthAuthorizationException(validation.Error ?? "OIDC metadata endpoint is blocked.");

            try
            {
                AiOutboundResponse response = await _gateway
                    .SendAsync(new AiOutboundRequest(HttpMethod.Get, validation.Endpoint!), cancel)
                    .ConfigureAwait(false);
                return response.Body;
            }
            catch (AiOutboundRequestException)
            {
                throw new AiOAuthAuthorizationException("OIDC metadata could not be retrieved.");
            }
        }
    }
}
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public interface IAiOidcConfigurationManager
{
    Task<OpenIdConnectConfiguration> GetConfigurationAsync(string metadataAddress, CancellationToken cancellationToken = default);
}
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Configuration;
using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.SiteTransfer.Domain.Connection;

namespace UMBFY.Umbraco.SiteTransfer.Services;

/// <summary>
/// Turns the key a peer sent into what it may do. A deploy key only deploys while this site accepts deployments;
/// otherwise it reads, so switching the setting off is enough to stop every peer.
/// </summary>
public sealed class InboundAccessResolver(
    ICredentialAdministrationService credentials,
    IOptionsMonitor<SiteTransferOptions> options)
{
    public const string NotAcceptedErrorCode = "DeploymentsNotAccepted";

    public async Task<InboundAccess> ResolveAsync(string? apiKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return InboundAccess.None;
        }

        SiteTransferOptions current = options.CurrentValue;
        InboundAccess access = KeysMatch(apiKey, current.RemoteApiKey)
            ? InboundAccess.Deploy
            : await credentials.MatchInboundApiKeyAsync(apiKey, cancellationToken).ConfigureAwait(false);

        return access == InboundAccess.Deploy && !current.AllowInboundDeployments ? InboundAccess.Read : access;
    }

    /// <summary>Compares without telling a caller, by timing, how much of the key was right.</summary>
    internal static bool KeysMatch(string provided, string? expected) =>
        !string.IsNullOrWhiteSpace(expected)
        && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}

using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Configuration;
using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.SiteTransfer.Domain.Approval;
using UMBFY.Umbraco.SiteTransfer.Domain.Environments;
using UMBFY.Umbraco.SiteTransfer.Security;

namespace UMBFY.Umbraco.SiteTransfer.Services;

public sealed class DeploymentRuleResolver(
    IEnvironmentRegistry registry,
    IOptionsMonitor<SiteTransferOptions> options) : IDeploymentRuleResolver
{
    public async Task<DeploymentRule> ResolveAsync(
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default)
    {
        ManagedEnvironment? target = await registry
            .GetByIdAsync(targetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        return target is null
            ? DeploymentRule.Approval
            : options.CurrentValue.DeploymentRules.For(EffectiveType(target, options.CurrentValue));
    }

    /// <summary>
    /// This site registers itself as "Local" wherever it runs. What counts for the rule is the type it was given in
    /// settings, or deploying into a production site from its own backoffice would pass as local.
    /// </summary>
    internal static EnvironmentType EffectiveType(ManagedEnvironment target, SiteTransferOptions options)
    {
        if (!IsThisSite(target, options))
        {
            return target.Type;
        }

        return Enum.TryParse(options.LocalEnvironmentType, ignoreCase: true, out EnvironmentType own)
            ? own
            : EnvironmentType.Custom;
    }

    internal static bool IsThisSite(ManagedEnvironment environment, SiteTransferOptions options) =>
        environment.Endpoint is null
        || (!string.IsNullOrWhiteSpace(options.LocalIdentity)
            && (string.Equals(environment.Connection.VerifiedRemoteIdentity, options.LocalIdentity, StringComparison.OrdinalIgnoreCase)
                || (RemoteEndpointValidator.IsLoopbackHost(environment.Endpoint.Host)
                    && string.Equals(environment.Connection.ExpectedRemoteIdentity, options.LocalIdentity, StringComparison.Ordinal))));
}

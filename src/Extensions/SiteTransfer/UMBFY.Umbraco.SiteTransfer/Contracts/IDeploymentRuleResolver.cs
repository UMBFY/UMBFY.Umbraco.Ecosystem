using UMBFY.Umbraco.SiteTransfer.Domain.Approval;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

/// <summary>Which rule applies to a target right now. An environment that is not registered needs approval.</summary>
public interface IDeploymentRuleResolver
{
    Task<DeploymentRule> ResolveAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default);
}

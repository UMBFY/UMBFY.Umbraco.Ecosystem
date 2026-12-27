using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Which rule applies to a target right now. An environment that is not registered needs approval.</summary>
public interface IDeploymentRuleResolver
{
    Task<DeploymentRule> ResolveAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default);
}

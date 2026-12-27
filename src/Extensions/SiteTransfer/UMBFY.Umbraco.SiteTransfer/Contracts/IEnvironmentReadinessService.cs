using UMBFY.Umbraco.SiteTransfer.Domain.Onboarding;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

/// <summary>Runs the readiness checks behind the setup wizard and the Overview readiness banner.</summary>
public interface IEnvironmentReadinessService
{
    Task<ReadinessReport> RunAsync(CancellationToken cancellationToken = default);
}

using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IImpactStore
{
    Task<ImpactAnalysis> SaveAsync(ImpactAnalysis analysis, CancellationToken cancellationToken = default);

    Task<ImpactAnalysis?> GetByIdAsync(Guid impactId, CancellationToken cancellationToken = default);

    Task<ImpactAnalysis?> GetByReuseKeyAsync(
        Guid comparisonId,
        string comparisonFingerprint,
        string dependencyGraphFingerprint,
        string schemaVersion,
        string policyVersion,
        CancellationToken cancellationToken = default);

    Task<ImpactAnalysis?> GetLatestForComparisonAsync(
        Guid comparisonId,
        CancellationToken cancellationToken = default);
}

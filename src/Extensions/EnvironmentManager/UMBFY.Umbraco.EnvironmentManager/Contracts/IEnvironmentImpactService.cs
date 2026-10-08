using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentImpactService
{
    Task<ImpactAnalysis> AnalyzeAsync(
        Guid comparisonId,
        bool persist = true,
        bool includeDriftContext = true,
        CancellationToken cancellationToken = default);

    Task<ImpactAnalysis?> GetAsync(Guid impactId, CancellationToken cancellationToken = default);

    Task<ImpactAnalysis?> GetForComparisonAsync(Guid comparisonId, CancellationToken cancellationToken = default);

    Task<ImpactFindingPage> GetFindingsAsync(
        Guid impactId,
        ImpactRiskLevel? riskLevel = null,
        ImpactDisposition? disposition = null,
        ChangeNature? changeNature = null,
        DifferenceState? differenceState = null,
        SnapshotItemKind? kind = null,
        bool? destructiveOnly = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}

public sealed record ImpactFindingPage(
    ImpactAnalysis Analysis,
    IReadOnlyList<ImpactFinding> Findings,
    int TotalFiltered);

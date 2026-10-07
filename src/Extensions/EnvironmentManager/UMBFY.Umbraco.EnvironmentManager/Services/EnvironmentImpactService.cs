using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-06 orchestration: comparison + dependency analysis → impact/risk.
/// Reuse key: comparison fingerprint + dependency graph fingerprint + schema + policy.
/// </summary>
public sealed class EnvironmentImpactService : IEnvironmentImpactService
{
    private readonly IComparisonStore _comparisons;
    private readonly IEnvironmentDependencyService _dependencies;
    private readonly IImpactStore _store;
    private readonly ImpactAnalysisEngine _engine;
    private readonly IEnvironmentDriftService? _drift;
    private readonly ConcurrentDictionary<string, ImpactAnalysis> _cache = new(StringComparer.Ordinal);

    public EnvironmentImpactService(
        IComparisonStore comparisons,
        IEnvironmentDependencyService dependencies,
        IImpactStore store,
        ImpactAnalysisEngine engine,
        IEnvironmentDriftService? drift = null)
    {
        _comparisons = Ensure.NotNull(comparisons, nameof(comparisons));
        _dependencies = Ensure.NotNull(dependencies, nameof(dependencies));
        _store = Ensure.NotNull(store, nameof(store));
        _engine = Ensure.NotNull(engine, nameof(engine));
        _drift = drift;
    }

    public async Task<ImpactAnalysis> AnalyzeAsync(
        Guid comparisonId,
        bool persist = true,
        bool includeDriftContext = true,
        CancellationToken cancellationToken = default)
    {
        EnvironmentComparison comparison = await _comparisons.GetByIdAsync(comparisonId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Comparison '{comparisonId}' was not found.");

        DependencyAnalysis dependency = await _dependencies
            .AnalyzeComparisonAsync(comparisonId, persist: true, cancellationToken)
            .ConfigureAwait(false);

        string cacheKey = CacheKey(
            comparison.Id,
            comparison.ComparisonFingerprint,
            dependency.GraphFingerprint);

        if (_cache.TryGetValue(cacheKey, out ImpactAnalysis? cached))
        {
            return cached;
        }

        ImpactAnalysis? reused = await _store
            .GetByReuseKeyAsync(
                comparison.Id,
                comparison.ComparisonFingerprint,
                dependency.GraphFingerprint,
                ImpactAnalysisSchemaVersion.CurrentLabel,
                ImpactRiskPolicyVersion.CurrentLabel,
                cancellationToken)
            .ConfigureAwait(false);

        if (reused is not null)
        {
            _cache[cacheKey] = reused;
            return reused;
        }

        bool drift = false;
        if (includeDriftContext && _drift is not null)
        {
            try
            {
                DriftSummary? summary = await _drift
                    .GetSummaryAsync(comparison.TargetEnvironmentId, cancellationToken)
                    .ConfigureAwait(false);
                drift = summary is not null
                        && summary.Status is DriftStatus.Drifted or DriftStatus.Conflict;
            }
            catch
            {
                drift = false;
            }
        }

        ImpactAnalysis analysis = _engine.Analyze(comparison, dependency, targetHasActiveDrift: drift);
        if (persist)
        {
            analysis = await _store.SaveAsync(analysis, cancellationToken).ConfigureAwait(false);
        }

        _cache[cacheKey] = analysis;
        return analysis;
    }

    public Task<ImpactAnalysis?> GetAsync(Guid impactId, CancellationToken cancellationToken = default) =>
        _store.GetByIdAsync(impactId, cancellationToken);

    public Task<ImpactAnalysis?> GetForComparisonAsync(Guid comparisonId, CancellationToken cancellationToken = default) =>
        _store.GetLatestForComparisonAsync(comparisonId, cancellationToken);

    public async Task<ImpactFindingPage> GetFindingsAsync(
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
        CancellationToken cancellationToken = default)
    {
        ImpactAnalysis analysis = await _store.GetByIdAsync(impactId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Impact analysis '{impactId}' was not found.");

        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);

        IEnumerable<ImpactFinding> filtered = analysis.Findings;
        if (riskLevel is not null)
        {
            filtered = filtered.Where(f => f.RiskLevel == riskLevel);
        }

        if (disposition is not null)
        {
            filtered = filtered.Where(f => f.Disposition == disposition);
        }

        if (changeNature is not null)
        {
            filtered = filtered.Where(f => f.ChangeNature == changeNature);
        }

        if (differenceState is not null)
        {
            filtered = filtered.Where(f => f.DifferenceState == differenceState);
        }

        if (kind is not null)
        {
            filtered = filtered.Where(f => f.Kind == kind);
        }

        if (destructiveOnly == true)
        {
            filtered = filtered.Where(f =>
                f.ChangeNature == ChangeNature.Destructive || f.DestructiveChanges.Count > 0);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(f =>
                f.DifferenceStableKey.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                f.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                f.Reasons.Any(r => r.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        ImpactFinding[] all = filtered
            .OrderByDescending(f => f.RiskScore)
            .ThenBy(f => f.DifferenceStableKey, StringComparer.Ordinal)
            .ToArray();

        return new ImpactFindingPage(analysis, all.Skip(skip).Take(take).ToArray(), all.Length);
    }

    private static string CacheKey(Guid comparisonId, string comparisonFingerprint, string graphFingerprint) =>
        $"{comparisonId:D}|{comparisonFingerprint}|{graphFingerprint}|{ImpactAnalysisSchemaVersion.CurrentLabel}|{ImpactRiskPolicyVersion.CurrentLabel}";
}

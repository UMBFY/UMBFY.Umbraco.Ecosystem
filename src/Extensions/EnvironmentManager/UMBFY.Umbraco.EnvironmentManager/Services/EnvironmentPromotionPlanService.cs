using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-07 orchestration: comparison + dependencies + impact → immutable promotion plan.
/// Read-only regarding Umbraco mutation. Never executes plans.
/// </summary>
public sealed class EnvironmentPromotionPlanService : IEnvironmentPromotionPlanService
{
    private readonly IComparisonStore _comparisons;
    private readonly IEnvironmentDependencyService _dependencies;
    private readonly IEnvironmentImpactService _impact;
    private readonly IPromotionPlanStore _store;
    private readonly ISnapshotStore _snapshots;
    private readonly IEnvironmentRegistry _registry;
    private readonly PromotionPlanEngine _engine;
    private readonly DependencyAnalysisEngine _dependencyEngine;
    private readonly ConcurrentDictionary<string, PromotionPlan> _cache = new(StringComparer.Ordinal);

    public EnvironmentPromotionPlanService(
        IComparisonStore comparisons,
        IEnvironmentDependencyService dependencies,
        IEnvironmentImpactService impact,
        IPromotionPlanStore store,
        ISnapshotStore snapshots,
        IEnvironmentRegistry registry,
        PromotionPlanEngine engine,
        DependencyAnalysisEngine dependencyEngine)
    {
        _comparisons = Ensure.NotNull(comparisons, nameof(comparisons));
        _dependencies = Ensure.NotNull(dependencies, nameof(dependencies));
        _impact = Ensure.NotNull(impact, nameof(impact));
        _store = Ensure.NotNull(store, nameof(store));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _registry = Ensure.NotNull(registry, nameof(registry));
        _engine = Ensure.NotNull(engine, nameof(engine));
        _dependencyEngine = Ensure.NotNull(dependencyEngine, nameof(dependencyEngine));
    }

    public async Task<PromotionPlan> CreateAsync(
        Guid comparisonId,
        PlanSelection selection,
        Guid? impactAnalysisId = null,
        string? createdBy = null,
        bool persist = true,
        CancellationToken cancellationToken = default)
    {
        EnvironmentComparison comparison = await _comparisons.GetByIdAsync(comparisonId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Comparison '{comparisonId}' was not found.");

        if (comparison.SourceEnvironmentId == comparison.TargetEnvironmentId)
        {
            throw new InvalidOperationException("Source and target environments must differ.");
        }

        ManagedEnvironment? sourceEnv = await _registry.GetByIdAsync(comparison.SourceEnvironmentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Source environment was not found.");
        ManagedEnvironment? targetEnv = await _registry.GetByIdAsync(comparison.TargetEnvironmentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Target environment was not found.");

        EnvironmentSnapshot? sourceSnap = await _snapshots
            .GetBySnapshotIdAsync(comparison.SourceSnapshotId, cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot? targetSnap = await _snapshots
            .GetBySnapshotIdAsync(comparison.TargetSnapshotId, cancellationToken)
            .ConfigureAwait(false);

        if (sourceSnap is null || sourceSnap.Status != SnapshotCaptureStatus.Completed)
        {
            throw new InvalidOperationException("Source snapshot is missing or not Completed.");
        }

        if (targetSnap is null || targetSnap.Status != SnapshotCaptureStatus.Completed)
        {
            throw new InvalidOperationException("Target snapshot is missing or not Completed.");
        }

        DependencyAnalysis dependency = await _dependencies
            .AnalyzeComparisonAsync(comparisonId, persist: true, cancellationToken)
            .ConfigureAwait(false);

        // Target graph (ENV-05 AnalyzeSnapshot) for delete ordering / unsafe-delete — not a second comparison engine.
        DependencyAnalysis targetDependency = _dependencyEngine.AnalyzeSnapshot(targetSnap);

        ImpactAnalysis impact = impactAnalysisId is Guid id
            ? await _impact.GetAsync(id, cancellationToken).ConfigureAwait(false)
              ?? throw new InvalidOperationException($"Impact analysis '{id}' was not found.")
            : await _impact.AnalyzeAsync(comparisonId, persist: true, includeDriftContext: true, cancellationToken)
                .ConfigureAwait(false);

        if (impact.ComparisonId != comparisonId)
        {
            throw new InvalidOperationException("Impact analysis does not belong to the requested comparison.");
        }

        PromotionPlan plan = _engine.CreatePlan(
            comparison,
            dependency,
            impact,
            selection,
            createdBy: createdBy,
            targetDependencyAnalysis: targetDependency);

        string? targetIdentity = targetEnv.Connection.VerifiedRemoteIdentity
            ?? targetEnv.Connection.ExpectedRemoteIdentity;
        plan = plan.WithTargetRemoteIdentity(targetIdentity);

        string reuseKey = $"{comparisonId:D}|{plan.PlanFingerprint}|{plan.SchemaVersion}|{plan.PolicyVersion}";
        if (_cache.TryGetValue(reuseKey, out PromotionPlan? cached))
        {
            return cached;
        }

        if (persist)
        {
            PromotionPlan? reused = await _store
                .GetByReuseKeyAsync(
                    comparisonId,
                    plan.PlanFingerprint,
                    plan.SchemaVersion,
                    plan.PolicyVersion,
                    cancellationToken)
                .ConfigureAwait(false);
            if (reused is not null)
            {
                _cache[reuseKey] = reused;
                return reused;
            }

            // Supersede prior non-stale plans for same comparison with different fingerprint
            IReadOnlyList<PromotionPlan> prior = await _store
                .ListAsync(comparisonId: comparisonId, take: 20, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            foreach (PromotionPlan old in prior.Where(p =>
                         p.Status is PlanStatus.Ready or PlanStatus.Draft or PlanStatus.Blocked
                         && !string.Equals(p.PlanFingerprint, plan.PlanFingerprint, StringComparison.Ordinal)))
            {
                await _store.MarkStatusAsync(old.Id, PlanStatus.Superseded, supersededByPlanId: plan.Id, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }

            plan = await _store.SaveAsync(plan, cancellationToken).ConfigureAwait(false);
        }

        _cache[reuseKey] = plan;
        _ = sourceEnv;
        _ = targetEnv;
        return plan;
    }

    public Task<PromotionPlan?> GetAsync(Guid planId, CancellationToken cancellationToken = default) =>
        _store.GetByIdAsync(planId, cancellationToken);

    public Task<IReadOnlyList<PromotionPlan>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? comparisonId = null,
        PlanStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _store.ListAsync(sourceEnvironmentId, targetEnvironmentId, comparisonId, status, skip, take, cancellationToken);

    public async Task<PlanFreshnessResult> ValidateFreshnessAsync(
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        PromotionPlan plan = await _store.GetByIdAsync(planId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Plan '{planId}' was not found.");

        ManagedEnvironment? targetEnv = await _registry.GetByIdAsync(plan.TargetEnvironmentId, cancellationToken).ConfigureAwait(false);
        string? plannedIdentity = plan.TargetRemoteIdentity;
        string? currentIdentity = targetEnv?.Connection.VerifiedRemoteIdentity
            ?? targetEnv?.Connection.ExpectedRemoteIdentity;

        // Identity mismatch when current registration identity differs from the identity captured at plan time.
        if (!string.IsNullOrWhiteSpace(plannedIdentity)
            && !string.IsNullOrWhiteSpace(currentIdentity)
            && !string.Equals(plannedIdentity, currentIdentity, StringComparison.Ordinal))
        {
            var mismatch = new PlanFreshnessResult(
                FreshnessState.IdentityMismatch,
                $"Target identity mismatch: planned '{plannedIdentity}', current '{currentIdentity}'.",
                plan.SourceSnapshotFingerprint,
                plan.TargetSnapshotFingerprint,
                null,
                null,
                plannedIdentity,
                currentIdentity);
            await _store.MarkStatusAsync(plan.Id, PlanStatus.Blocked, staleReason: mismatch.Reason, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return mismatch;
        }

        EnvironmentSnapshot? plannedSource = await _snapshots
            .GetBySnapshotIdAsync(plan.SourceSnapshotId, cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot? plannedTarget = await _snapshots
            .GetBySnapshotIdAsync(plan.TargetSnapshotId, cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot? latestSource = await _snapshots
            .GetLatestSuccessfulAsync(plan.SourceEnvironmentId, plannedSource?.Scope, cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot? latestTarget = await _snapshots
            .GetLatestSuccessfulAsync(plan.TargetEnvironmentId, plannedTarget?.Scope, cancellationToken)
            .ConfigureAwait(false);

        string? currentSourceFp = latestSource?.StateFingerprint;
        string? currentTargetFp = latestTarget?.StateFingerprint;

        bool sourceChanged = !string.IsNullOrWhiteSpace(currentSourceFp)
                             && !string.Equals(currentSourceFp, plan.SourceSnapshotFingerprint, StringComparison.Ordinal);
        bool targetChanged = !string.IsNullOrWhiteSpace(currentTargetFp)
                             && !string.Equals(currentTargetFp, plan.TargetSnapshotFingerprint, StringComparison.Ordinal);

        FreshnessState state = (sourceChanged, targetChanged) switch
        {
            (true, true) => FreshnessState.BothChanged,
            (true, false) => FreshnessState.SourceChanged,
            (false, true) => FreshnessState.TargetChanged,
            _ => FreshnessState.Fresh,
        };

        string? reason = state switch
        {
            FreshnessState.SourceChanged => "SourceChanged",
            FreshnessState.TargetChanged => "TargetChanged",
            FreshnessState.BothChanged => "SourceChanged+TargetChanged",
            _ => null,
        };

        var result = new PlanFreshnessResult(
            state,
            reason,
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint,
            currentSourceFp,
            currentTargetFp,
            plannedIdentity,
            currentIdentity);

        if (!result.IsFresh && plan.Status is PlanStatus.Ready or PlanStatus.Draft)
        {
            await _store.MarkStatusAsync(plan.Id, PlanStatus.Stale, staleReason: reason, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        return result;
    }

    public async Task<PreflightResult> RunPreflightAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        PromotionPlan? plan = await _store.GetByIdAsync(planId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Plan '{planId}' was not found.");

        PlanFreshnessResult freshness = await ValidateFreshnessAsync(planId, cancellationToken).ConfigureAwait(false);

        // Reload after possible stale mark
        plan = await _store.GetByIdAsync(planId, cancellationToken).ConfigureAwait(false) ?? plan;

        return PlanPreflightEngine.Run(plan, freshness);
    }
}

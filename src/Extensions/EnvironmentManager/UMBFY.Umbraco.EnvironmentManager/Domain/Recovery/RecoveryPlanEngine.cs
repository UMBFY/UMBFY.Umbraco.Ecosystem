using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Pure recovery plan engine.
/// Builds dependency-safe recovery steps from an assessment.
/// Does not mutate environments, query Umbraco, or call HTTP.
/// </summary>
public sealed class RecoveryPlanEngine
{
    public RecoveryPlan CreatePlan(
        RecoveryAssessment assessment,
        Deployment deployment,
        PromotionPlan originalPlan,
        EnvironmentSnapshot baseline,
        EnvironmentSnapshot observed,
        DependencyAnalysis observedDependencies,
        string createdBy,
        RecoveryMode mode = RecoveryMode.FullManagedState,
        IReadOnlySet<string>? selectedStableKeys = null,
        Guid? planId = null,
        DependencyAnalysis? baselineDependencies = null)
    {
        Ensure.NotNull(assessment, nameof(assessment));
        Ensure.NotNull(deployment, nameof(deployment));
        Ensure.NotNull(originalPlan, nameof(originalPlan));
        Ensure.NotNull(baseline, nameof(baseline));
        Ensure.NotNull(observed, nameof(observed));
        Ensure.NotNull(observedDependencies, nameof(observedDependencies));
        Ensure.NotEmpty(createdBy, nameof(createdBy));

        Guid id = planId ?? Guid.NewGuid();
        DateTimeOffset createdUtc = DateTimeOffset.UtcNow;

        HashSet<string>? selected = mode == RecoveryMode.Selected && selectedStableKeys is not null
            ? new HashSet<string>(selectedStableKeys, StringComparer.Ordinal)
            : null;

        Dictionary<string, SnapshotItem> baselineByKey = baseline.Items
            .GroupBy(i => i.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        Dictionary<string, int> originalSequence = originalPlan.Steps
            .GroupBy(s => s.DifferenceStableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Min(s => s.Sequence), StringComparer.Ordinal);

        IReadOnlyList<string> topoOrder = observedDependencies.Order.OrderedStableKeys;
        var topoIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < topoOrder.Count; i++)
        {
            topoIndex[topoOrder[i]] = i;
        }

        // What was deleted is not in the observed graph, only in that of the state to go back to.
        Dictionary<string, int> restoreIndex = baselineDependencies is null
            ? topoIndex
            : baselineDependencies.Order.OrderedStableKeys
                .Select((key, index) => (key, index))
                .ToDictionary(k => k.key, k => k.index, StringComparer.Ordinal);

        List<RecoveryRecommendedOperation> candidates = assessment.RecommendedOperations
            .Where(o => o.Operation is RecoveryOperation.RestoreDeleted
                or RecoveryOperation.RestoreModified
                or RecoveryOperation.RemoveCreated
                or RecoveryOperation.Blocked)
            .Where(o => selected is null || selected.Contains(o.StableKey))
            .ToList();

        if (mode == RecoveryMode.AssessmentOnly)
        {
            candidates = candidates
                .Where(o => o.Operation == RecoveryOperation.Blocked)
                .ToList();
        }

        // Restore* first (dependency order: dependencies before dependents), then RemoveCreated (reverse).
        List<RecoveryRecommendedOperation> restores = candidates
            .Where(o => o.Operation is RecoveryOperation.RestoreDeleted or RecoveryOperation.RestoreModified)
            .OrderBy(o => TopoOrOriginal(o.StableKey, restoreIndex, originalSequence, ascending: true))
            .ThenBy(o => o.StableKey, StringComparer.Ordinal)
            .ToList();

        List<RecoveryRecommendedOperation> removals = candidates
            .Where(o => o.Operation == RecoveryOperation.RemoveCreated)
            .OrderByDescending(o => TopoOrOriginal(o.StableKey, topoIndex, originalSequence, ascending: true))
            .ThenByDescending(o => o.StableKey, StringComparer.Ordinal)
            .ToList();

        List<RecoveryRecommendedOperation> blocked = candidates
            .Where(o => o.Operation == RecoveryOperation.Blocked)
            .OrderBy(o => o.StableKey, StringComparer.Ordinal)
            .ToList();

        var orderedOps = new List<RecoveryRecommendedOperation>();
        orderedOps.AddRange(restores);
        orderedOps.AddRange(removals);
        orderedOps.AddRange(blocked);

        var findings = new List<RecoveryFinding>(assessment.Findings);
        var steps = new List<RecoveryPlanStep>(orderedOps.Count);
        int sequence = 1;

        foreach (RecoveryRecommendedOperation op in orderedOps)
        {
            string? canonical = op.CanonicalData;
            if (canonical is null
                && op.Operation is RecoveryOperation.RestoreDeleted or RecoveryOperation.RestoreModified
                && baselineByKey.TryGetValue(op.StableKey, out SnapshotItem? baselineItem))
            {
                canonical = baselineItem.CanonicalData;
            }

            string? blockedReason = op.BlockedReason;
            RecoveryOperation operation = op.Operation;

            if (operation is not RecoveryOperation.Blocked
                && !RecoveryRestoreSupport.CanRestore(op.Kind, operation))
            {
                blockedReason = RecoveryRestoreSupport.UnsupportedReason(op.Kind, operation);
                operation = RecoveryOperation.Blocked;
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.UnsupportedRestoreOperation,
                    RecoveryFindingSeverity.Critical,
                    op.Kind,
                    op.StableKey,
                    op.Operation.ToString(),
                    "Unsupported",
                    null,
                    blockedReason));
            }

            if (operation == RecoveryOperation.RemoveCreated
                && HasUnexpectedDependents(op.StableKey, observedDependencies, assessment))
            {
                blockedReason = "Unsafe deletion: new dependents introduced after deployment.";
                operation = RecoveryOperation.Blocked;
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.UnsafeDeletion,
                    RecoveryFindingSeverity.Critical,
                    op.Kind,
                    op.StableKey,
                    null,
                    null,
                    null,
                    blockedReason));
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.NewDependentIntroduced,
                    RecoveryFindingSeverity.Critical,
                    op.Kind,
                    op.StableKey,
                    null,
                    null,
                    null,
                    $"New dependent introduced for {op.DisplayName}."));
            }

            IReadOnlyList<StepCondition> preconditions = BuildPreconditions(operation, op, baselineByKey);
            IReadOnlyList<StepCondition> postconditions = BuildPostconditions(operation, op, baselineByKey);

            string stepFp = RecoveryPlanFingerprint.ComputeStep(
                operation,
                op.Kind,
                op.StableKey,
                op.ExpectedFingerprint,
                op.BaselineFingerprint ?? (baselineByKey.TryGetValue(op.StableKey, out SnapshotItem? b) ? b.Fingerprint : null),
                op.ObservedFingerprint,
                canonical,
                op.DependencyStableKeys,
                blockedReason);

            steps.Add(new RecoveryPlanStep(
                Guid.NewGuid(),
                sequence++,
                operation,
                op.Kind,
                op.Identity,
                op.DisplayName,
                op.StableKey,
                canonical,
                op.ExpectedFingerprint,
                op.BaselineFingerprint ?? (baselineByKey.TryGetValue(op.StableKey, out SnapshotItem? bb) ? bb.Fingerprint : null),
                op.ObservedFingerprint,
                preconditions,
                postconditions,
                op.DependencyStableKeys,
                stepFp,
                blockedReason));
        }

        bool hasBlocked = steps.Any(s => s.Operation == RecoveryOperation.Blocked || !string.IsNullOrWhiteSpace(s.BlockedReason))
                          || assessment.Status == RecoveryAssessmentStatus.Blocked
                          || assessment.Status == RecoveryAssessmentStatus.Failed
                          || findings.Any(f => f.Severity is RecoveryFindingSeverity.Critical or RecoveryFindingSeverity.Error
                                               && f.Code is RecoveryFindingCode.Conflict
                                                   or RecoveryFindingCode.TargetChangedAfterDeployment
                                                   or RecoveryFindingCode.OriginalObjectModified
                                                   or RecoveryFindingCode.UnsupportedRestoreOperation
                                                   or RecoveryFindingCode.UnsafeDeletion
                                                   or RecoveryFindingCode.RequiredDependencyMissing);

        RecoveryPlanStatus status = assessment.Status switch
        {
            RecoveryAssessmentStatus.Failed => RecoveryPlanStatus.Failed,
            _ when hasBlocked => RecoveryPlanStatus.Blocked,
            RecoveryAssessmentStatus.Incomplete => RecoveryPlanStatus.Draft,
            _ => RecoveryPlanStatus.Ready,
        };

        bool destructive = steps.Any(s =>
            s.Operation is RecoveryOperation.RemoveCreated or RecoveryOperation.RestoreDeleted);

        ImpactRiskLevel risk = ComputeRisk(steps, destructive);

        string? expectedDescriptor = BuildExpectedStateDescriptor(steps, baselineByKey);

        // Deterministic step ids from fingerprint material (exclude Guid.NewGuid variance from plan fingerprint).
        // Recompute fingerprints with stable sequence already assigned; plan fingerprint uses step fingerprints only.
        string fingerprint = RecoveryPlanFingerprint.Compute(
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            deployment.DeploymentFingerprint,
            originalPlan.PlanFingerprint,
            assessment.Fingerprint,
            status,
            mode,
            risk,
            destructive,
            expectedDescriptor,
            steps,
            findings);

        return new RecoveryPlan(
            id,
            assessment.Id,
            deployment.Id,
            deployment.DeploymentFingerprint,
            originalPlan.Id,
            originalPlan.PlanFingerprint,
            deployment.TargetEnvironmentId,
            deployment.TargetRemoteIdentity,
            assessment.BaselineSnapshotId,
            assessment.ObservedSnapshotId,
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            status,
            mode,
            createdBy.Trim(),
            createdUtc,
            steps,
            findings,
            risk,
            destructive,
            fingerprint,
            expectedDescriptor);
    }

    private static int TopoOrOriginal(
        string stableKey,
        IReadOnlyDictionary<string, int> topoIndex,
        IReadOnlyDictionary<string, int> originalSequence,
        bool ascending)
    {
        if (topoIndex.TryGetValue(stableKey, out int topo))
        {
            return topo;
        }

        if (originalSequence.TryGetValue(stableKey, out int seq))
        {
            return ascending ? seq : -seq;
        }

        return int.MaxValue / 2;
    }

    private static bool HasUnexpectedDependents(
        string stableKey,
        DependencyAnalysis observedDependencies,
        RecoveryAssessment assessment)
    {
        // Edges where From depends on this key — a new dependent exists if From is a subsequent change.
        var subsequentKeys = new HashSet<string>(
            assessment.SubsequentChanges.Select(c => c.StableKey),
            StringComparer.Ordinal);

        return observedDependencies.Edges.Any(e =>
            string.Equals(e.ToStableKey, stableKey, StringComparison.Ordinal)
            && subsequentKeys.Contains(e.FromStableKey));
    }

    private static IReadOnlyList<StepCondition> BuildPreconditions(
        RecoveryOperation operation,
        RecoveryRecommendedOperation op,
        IReadOnlyDictionary<string, SnapshotItem> baselineByKey)
    {
        var list = new List<StepCondition>();
        switch (operation)
        {
            case RecoveryOperation.RestoreDeleted:
                list.Add(new StepCondition("TargetAbsent", $"Target {op.DisplayName} must be absent before restore."));
                if (baselineByKey.ContainsKey(op.StableKey))
                {
                    list.Add(new StepCondition(
                        "BaselineCanonicalAvailable",
                        "Baseline canonical data available for restore.",
                        op.BaselineFingerprint));
                }

                break;
            case RecoveryOperation.RestoreModified:
                list.Add(new StepCondition(
                    "ObservedMatchesExpectedOrKnown",
                    "Observed fingerprint must still match assessment observation.",
                    op.ObservedFingerprint));
                list.Add(new StepCondition(
                    "BaselineCanonicalAvailable",
                    "Baseline canonical data available for restore.",
                    op.BaselineFingerprint));
                break;
            case RecoveryOperation.RemoveCreated:
                list.Add(new StepCondition(
                    "TargetPresent",
                    $"Target {op.DisplayName} must be present before removal.",
                    op.ObservedFingerprint));
                break;
        }

        return list;
    }

    private static IReadOnlyList<StepCondition> BuildPostconditions(
        RecoveryOperation operation,
        RecoveryRecommendedOperation op,
        IReadOnlyDictionary<string, SnapshotItem> baselineByKey)
    {
        var list = new List<StepCondition>();
        switch (operation)
        {
            case RecoveryOperation.RestoreDeleted:
            case RecoveryOperation.RestoreModified:
            {
                string? fp = op.BaselineFingerprint
                             ?? (baselineByKey.TryGetValue(op.StableKey, out SnapshotItem? item)
                                 ? item.Fingerprint
                                 : null);
                list.Add(new StepCondition(
                    "MatchesBaselineFingerprint",
                    $"Observed state matches baseline for {op.DisplayName}.",
                    fp));
                break;
            }
            case RecoveryOperation.RemoveCreated:
                list.Add(new StepCondition("TargetAbsent", $"Target {op.DisplayName} must be absent after removal."));
                break;
        }

        return list;
    }

    private static ImpactRiskLevel ComputeRisk(IReadOnlyList<RecoveryPlanStep> steps, bool destructive)
    {
        if (steps.Any(s => s.Operation == RecoveryOperation.Blocked))
        {
            return ImpactRiskLevel.Critical;
        }

        if (destructive
            || steps.Any(s => s.Operation is RecoveryOperation.RemoveCreated or RecoveryOperation.RestoreDeleted))
        {
            return ImpactRiskLevel.High;
        }

        int actionable = steps.Count(s =>
            s.Operation is RecoveryOperation.RestoreModified);
        if (actionable >= 5)
        {
            return ImpactRiskLevel.Medium;
        }

        if (actionable > 0)
        {
            return ImpactRiskLevel.Low;
        }

        return ImpactRiskLevel.Info;
    }

    private static string? BuildExpectedStateDescriptor(
        IReadOnlyList<RecoveryPlanStep> steps,
        IReadOnlyDictionary<string, SnapshotItem> baselineByKey)
    {
        var lines = new List<string>();
        foreach (RecoveryPlanStep step in steps
                     .Where(s => s.Operation is not RecoveryOperation.Blocked and not RecoveryOperation.NoOp)
                     .OrderBy(s => s.StableKey, StringComparer.Ordinal))
        {
            string expected = step.Operation switch
            {
                RecoveryOperation.RemoveCreated => "ABSENT",
                RecoveryOperation.RestoreDeleted or RecoveryOperation.RestoreModified =>
                    step.BaselineFingerprint
                    ?? (baselineByKey.TryGetValue(step.StableKey, out SnapshotItem? item)
                        ? item.Fingerprint
                        : "BASELINE"),
                _ => "NOOP",
            };
            lines.Add($"{step.StableKey}={step.Operation}:{expected}");
        }

        if (lines.Count == 0)
        {
            return null;
        }

        return SnapshotFingerprint.Sha256Hex("recovery-expected-v1\n" + string.Join('\n', lines));
    }
}

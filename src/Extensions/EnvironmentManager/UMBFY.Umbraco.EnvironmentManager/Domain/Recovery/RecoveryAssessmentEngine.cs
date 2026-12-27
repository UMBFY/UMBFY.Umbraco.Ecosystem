using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Pure recovery assessment engine.
/// Three-way compares baseline (A), expected plan projection (B), and observed (C).
/// Does not mutate environments, query Umbraco, or call HTTP.
/// </summary>
public sealed class RecoveryAssessmentEngine
{
    private readonly SnapshotComparisonEngine _comparison;

    public RecoveryAssessmentEngine(SnapshotComparisonEngine? comparison = null)
    {
        _comparison = comparison ?? new SnapshotComparisonEngine();
    }

    public RecoveryAssessment Assess(
        Deployment deployment,
        PromotionPlan originalPlan,
        EnvironmentSnapshot baseline,
        EnvironmentSnapshot observed,
        EnvironmentSnapshot? sourceSnapshot,
        DependencyAnalysis observedDependencies,
        DeploymentVerification? existingVerification,
        string? currentTargetIdentity,
        string actor,
        RecoveryMode mode = RecoveryMode.FullManagedState,
        IReadOnlySet<string>? selectedStableKeys = null,
        Guid? assessmentId = null,
        DateTimeOffset? startedUtc = null)
    {
        Ensure.NotNull(deployment, nameof(deployment));
        Ensure.NotNull(originalPlan, nameof(originalPlan));
        Ensure.NotNull(baseline, nameof(baseline));
        Ensure.NotNull(observed, nameof(observed));
        Ensure.NotNull(observedDependencies, nameof(observedDependencies));
        Ensure.NotEmpty(actor, nameof(actor));

        DateTimeOffset started = startedUtc ?? DateTimeOffset.UtcNow;
        Guid id = assessmentId ?? Guid.NewGuid();
        DateTimeOffset completed = DateTimeOffset.UtcNow;
        _ = existingVerification; // optional enrichment reserved for later phases

        if (baseline.Status != SnapshotCaptureStatus.Completed
            || string.IsNullOrWhiteSpace(baseline.StateFingerprint))
        {
            return Failed(
                id,
                deployment,
                originalPlan,
                baseline,
                observed,
                actor,
                started,
                completed,
                mode,
                RecoveryFindingCode.RecoveryBaselineMissing,
                "Recovery baseline snapshot is missing or incomplete.");
        }

        if (!string.IsNullOrWhiteSpace(deployment.TargetRemoteIdentity)
            && !string.IsNullOrWhiteSpace(currentTargetIdentity)
            && !string.Equals(deployment.TargetRemoteIdentity, currentTargetIdentity, StringComparison.Ordinal))
        {
            return Failed(
                id,
                deployment,
                originalPlan,
                baseline,
                observed,
                actor,
                started,
                completed,
                mode,
                RecoveryFindingCode.IdentityMismatch,
                $"IdentityMismatch: planned '{deployment.TargetRemoteIdentity}', current '{currentTargetIdentity}'.");
        }

        if (observed.Status != SnapshotCaptureStatus.Completed)
        {
            var incompleteSummary = new RecoveryAssessmentSummary(0, 0, 0, 0, 1, 0, 0);
            var incompleteFindings = new[]
            {
                new RecoveryFinding(
                    RecoveryFindingCode.SnapshotIntegrityFailure,
                    RecoveryFindingSeverity.Error,
                    null,
                    deployment.TargetRemoteIdentity,
                    "Completed",
                    observed.Status.ToString(),
                    null,
                    "Observed snapshot is not Completed."),
            };
            string incompleteFp = RecoveryAssessmentFingerprint.Compute(
                RecoverySchemaVersion.CurrentLabel,
                RecoveryPolicyVersion.CurrentLabel,
                deployment.DeploymentFingerprint,
                originalPlan.PlanFingerprint,
                baseline.StateFingerprint,
                observed.StateFingerprint,
                RecoveryAssessmentStatus.Incomplete,
                mode,
                incompleteSummary,
                Array.Empty<RecoveryChange>(),
                Array.Empty<RecoveryChange>(),
                Array.Empty<RecoveryChange>(),
                Array.Empty<RecoveryChange>(),
                incompleteFindings,
                Array.Empty<RecoveryRecommendedOperation>());
            return new RecoveryAssessment(
                id,
                deployment.Id,
                deployment.DeploymentFingerprint,
                originalPlan.Id,
                originalPlan.PlanFingerprint,
                deployment.SourceEnvironmentId,
                deployment.TargetEnvironmentId,
                deployment.TargetRemoteIdentity,
                baseline.SnapshotId,
                baseline.StateFingerprint,
                observed.SnapshotId,
                observed.StateFingerprint,
                RecoverySchemaVersion.CurrentLabel,
                RecoveryPolicyVersion.CurrentLabel,
                RecoveryAssessmentStatus.Incomplete,
                mode,
                actor.Trim(),
                started,
                completed,
                Array.Empty<RecoveryChange>(),
                Array.Empty<RecoveryChange>(),
                Array.Empty<RecoveryChange>(),
                Array.Empty<RecoveryChange>(),
                incompleteFindings,
                Array.Empty<RecoveryRecommendedOperation>(),
                incompleteSummary,
                incompleteFp,
                "Observed snapshot is incomplete.");
        }

        Dictionary<string, SnapshotItem> baselineByKey = IndexByStableKey(baseline);
        Dictionary<string, SnapshotItem> observedByKey = IndexByStableKey(observed);
        Dictionary<string, SnapshotItem> sourceByKey = sourceSnapshot is null
            ? new Dictionary<string, SnapshotItem>(StringComparer.Ordinal)
            : IndexByStableKey(sourceSnapshot);

        Dictionary<Guid, PromotionStep> planStepsById = originalPlan.Steps.ToDictionary(s => s.Id);
        var plannedKeys = new HashSet<string>(
            originalPlan.Steps.Select(s => s.DifferenceStableKey),
            StringComparer.Ordinal);

        HashSet<string>? selected = mode == RecoveryMode.Selected && selectedStableKeys is not null
            ? new HashSet<string>(selectedStableKeys, StringComparer.Ordinal)
            : null;

        var applied = new List<RecoveryChange>();
        var unapplied = new List<RecoveryChange>();
        var conflicts = new List<RecoveryChange>();
        var findings = new List<RecoveryFinding>();
        var recommended = new List<RecoveryRecommendedOperation>();

        foreach (DeploymentStep depStep in deployment.Steps.OrderBy(s => s.Sequence))
        {
            if (!planStepsById.TryGetValue(depStep.PlanStepId, out PromotionStep? planStep))
            {
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.AmbiguousExecutionOutcome,
                    RecoveryFindingSeverity.Error,
                    depStep.Kind,
                    depStep.Identity,
                    null,
                    null,
                    null,
                    "Deployment step has no matching plan step."));
                continue;
            }

            string stableKey = planStep.DifferenceStableKey;
            if (selected is not null && !selected.Contains(stableKey))
            {
                continue;
            }

            baselineByKey.TryGetValue(stableKey, out SnapshotItem? baselineItem);
            observedByKey.TryGetValue(stableKey, out SnapshotItem? observedItem);
            string? expectedFp = ResolveExpectedFingerprint(planStep, sourceByKey, sourceSnapshot);
            string? baselineFp = baselineItem?.Fingerprint;
            string? observedFp = observedItem?.Fingerprint;

            if (depStep.Status is DeploymentStepStatus.Skipped
                or DeploymentStepStatus.Cancelled
                or DeploymentStepStatus.Pending
                or DeploymentStepStatus.Validating)
            {
                unapplied.Add(Change(
                    planStep,
                    RecoveryChangeClassification.Unapplied,
                    baselineFp,
                    expectedFp,
                    observedFp,
                    evidence: [$"Deployment step status: {depStep.Status}"]));
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.UnappliedChange,
                    RecoveryFindingSeverity.Info,
                    planStep.Kind,
                    stableKey,
                    expectedFp,
                    observedFp,
                    null,
                    $"Unapplied {planStep.Operation} {planStep.DisplayName}.",
                    [$"Status={depStep.Status}"]));
                continue;
            }

            if (depStep.Status == DeploymentStepStatus.Failed)
            {
                // Succeeded steps before this failure are handled in their own iterations.
                // Failed step itself is residual / unapplied unless observed already matches expected.
                if (MatchesExpected(planStep, observedItem, expectedFp))
                {
                    ClassifySucceeded(
                        planStep,
                        baselineItem,
                        observedItem,
                        expectedFp,
                        baselineFp,
                        observedFp,
                        applied,
                        unapplied,
                        conflicts,
                        findings,
                        recommended);
                }
                else
                {
                    unapplied.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Unapplied,
                        baselineFp,
                        expectedFp,
                        observedFp,
                        evidence: ["Deployment step Failed — treating as unapplied residual."]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.UnappliedChange,
                        RecoveryFindingSeverity.Warning,
                        planStep.Kind,
                        stableKey,
                        expectedFp,
                        observedFp,
                        null,
                        $"Failed step left unapplied residual for {planStep.DisplayName}.",
                        ["FailedAfterPossibleMutation=false"]));
                }

                continue;
            }

            if (depStep.Status == DeploymentStepStatus.Succeeded)
            {
                ClassifySucceeded(
                    planStep,
                    baselineItem,
                    observedItem,
                    expectedFp,
                    baselineFp,
                    observedFp,
                    applied,
                    unapplied,
                    conflicts,
                    findings,
                    recommended);
            }
            else
            {
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.AmbiguousExecutionOutcome,
                    RecoveryFindingSeverity.Warning,
                    planStep.Kind,
                    stableKey,
                    expectedFp,
                    observedFp,
                    null,
                    $"Ambiguous deployment step status {depStep.Status} for {planStep.DisplayName}."));
            }
        }

        SnapshotItem[] deletedByPlan = originalPlan.Steps
            .Where(s => s.Operation == PlanOperation.Delete)
            .Select(s => s.FindIn(baseline.Items))
            .OfType<SnapshotItem>()
            .ToArray();

        // Subsequent changes: baseline vs observed for keys NOT in original plan.
        EnvironmentComparison baselineVsObserved = _comparison.Compare(baseline, observed);
        var subsequent = new List<RecoveryChange>();
        foreach (EnvironmentDifference diff in baselineVsObserved.Differences
                     .Where(d => d.State is not DifferenceState.Unchanged)
                     .OrderBy(d => d.StableKey, StringComparer.Ordinal))
        {
            if (IsPlannedKey(diff, plannedKeys)
                || (diff.Kind == SnapshotItemKind.Composition && SchemaLinks.OwnersOf(diff.StableKey).Any(plannedKeys.Contains)))
            {
                continue;
            }

            if (selected is not null
                && !selected.Contains(diff.StableKey)
                && (diff.Source is null || !selected.Contains(diff.Source.StableKey))
                && (diff.Target is null || !selected.Contains(diff.Target.StableKey)))
            {
                continue;
            }

            // It only lost its mention of what the deployment deleted. That comes back with it.
            if (diff is { State: DifferenceState.Modified, Source: not null, Target: not null }
                && diff.Target.Fingerprint == SchemaLinks.FingerprintWithout(diff.Source, deletedByPlan))
            {
                recommended.Add(new RecoveryRecommendedOperation(
                    RecoveryOperation.RestoreModified,
                    diff.Kind,
                    diff.StableKey,
                    diff.Name,
                    diff.StableKey,
                    diff.Source.CanonicalData,
                    diff.Target.Fingerprint,
                    diff.Source.Fingerprint,
                    diff.Target.Fingerprint,
                    []));
                continue;
            }

            subsequent.Add(new RecoveryChange(
                diff.Kind,
                diff.StableKey,
                diff.Name,
                PlanOperation.NoOp,
                RecoveryChangeClassification.Subsequent,
                diff.SourceFingerprint,
                expectedFingerprint: null,
                diff.TargetFingerprint,
                fieldPaths: diff.FieldDifferences.Select(f => f.Path).ToArray(),
                evidence: [$"DifferenceState={diff.State}", $"LogicalIdentity={diff.LogicalIdentity}"]));

            findings.Add(new RecoveryFinding(
                RecoveryFindingCode.SubsequentChange,
                RecoveryFindingSeverity.Critical,
                diff.Kind,
                diff.StableKey,
                diff.SourceFingerprint,
                diff.TargetFingerprint,
                null,
                $"Subsequent managed-state change after deployment: {diff.State} {diff.Name}.",
                [$"Not part of original plan {originalPlan.PlanFingerprint[..Math.Min(12, originalPlan.PlanFingerprint.Length)]}…"]));

            findings.Add(new RecoveryFinding(
                RecoveryFindingCode.TargetChangedAfterDeployment,
                RecoveryFindingSeverity.Critical,
                diff.Kind,
                diff.StableKey,
                diff.SourceFingerprint,
                diff.TargetFingerprint,
                null,
                $"Target changed after deployment outside plan scope: {diff.Name}."));
        }

        // Restoring a type restores what it is composed of.
        var restored = recommended.Select(o => o.StableKey).ToHashSet(StringComparer.Ordinal);
        recommended.RemoveAll(o => o.Kind == SnapshotItemKind.Composition && SchemaLinks.OwnersOf(o.StableKey).Any(restored.Contains));

        // Validate support for recommended ops.
        for (int i = 0; i < recommended.Count; i++)
        {
            RecoveryRecommendedOperation op = recommended[i];
            if (op.Operation is RecoveryOperation.NoOp or RecoveryOperation.Blocked)
            {
                continue;
            }

            if (!RecoveryRestoreSupport.CanRestore(op.Kind, op.Operation))
            {
                string reason = RecoveryRestoreSupport.UnsupportedReason(op.Kind, op.Operation);
                recommended[i] = new RecoveryRecommendedOperation(
                    RecoveryOperation.Blocked,
                    op.Kind,
                    op.Identity,
                    op.DisplayName,
                    op.StableKey,
                    op.CanonicalData,
                    op.ExpectedFingerprint,
                    op.BaselineFingerprint,
                    op.ObservedFingerprint,
                    op.DependencyStableKeys,
                    reason);
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.UnsupportedRestoreOperation,
                    RecoveryFindingSeverity.Critical,
                    op.Kind,
                    op.StableKey,
                    op.Operation.ToString(),
                    "Unsupported",
                    null,
                    reason));
            }
        }

        // Dependency checks for restore recommendations.
        foreach (RecoveryRecommendedOperation op in recommended
                     .Where(o => o.Operation is RecoveryOperation.RestoreDeleted or RecoveryOperation.RestoreModified))
        {
            foreach (string depKey in op.DependencyStableKeys.OrderBy(k => k, StringComparer.Ordinal))
            {
                bool present = observedByKey.ContainsKey(depKey)
                               || baselineByKey.ContainsKey(depKey)
                               || observedDependencies.Nodes.Any(n =>
                                   string.Equals(n.StableKey, depKey, StringComparison.Ordinal));
                if (!present)
                {
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.RequiredDependencyMissing,
                        RecoveryFindingSeverity.Critical,
                        op.Kind,
                        op.StableKey,
                        depKey,
                        "Missing",
                        null,
                        $"Required dependency missing for recovery of {op.DisplayName}: {depKey}."));
                }
            }
        }

        int blockingCount = findings.Count(f =>
            f.Severity is RecoveryFindingSeverity.Critical or RecoveryFindingSeverity.Error
            && f.Code is RecoveryFindingCode.Conflict
                or RecoveryFindingCode.TargetChangedAfterDeployment
                or RecoveryFindingCode.OriginalObjectModified
                or RecoveryFindingCode.UnsupportedRestoreOperation
                or RecoveryFindingCode.RequiredDependencyMissing
                or RecoveryFindingCode.UnsafeDeletion
                or RecoveryFindingCode.ConcurrentDeployment
                or RecoveryFindingCode.NewDependentIntroduced
                or RecoveryFindingCode.SubsequentChange);
        int warningCount = findings.Count(f => f.Severity == RecoveryFindingSeverity.Warning);
        int actionable = recommended.Count(r =>
            r.Operation is RecoveryOperation.RestoreDeleted
                or RecoveryOperation.RestoreModified
                or RecoveryOperation.RemoveCreated);

        var summary = new RecoveryAssessmentSummary(
            applied.Count,
            unapplied.Count,
            subsequent.Count,
            conflicts.Count,
            blockingCount,
            warningCount,
            actionable);

        RecoveryAssessmentStatus status;
        if (conflicts.Count > 0 || blockingCount > 0 || recommended.Any(r => r.Operation == RecoveryOperation.Blocked))
        {
            status = RecoveryAssessmentStatus.Blocked;
        }
        else if (warningCount > 0)
        {
            status = RecoveryAssessmentStatus.EligibleWithWarnings;
        }
        else if (mode == RecoveryMode.AssessmentOnly)
        {
            status = RecoveryAssessmentStatus.Eligible;
        }
        else
        {
            status = RecoveryAssessmentStatus.Eligible;
        }

        string fingerprint = RecoveryAssessmentFingerprint.Compute(
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            deployment.DeploymentFingerprint,
            originalPlan.PlanFingerprint,
            baseline.StateFingerprint,
            observed.StateFingerprint,
            status,
            mode,
            summary,
            applied,
            unapplied,
            subsequent,
            conflicts,
            findings,
            recommended);

        return new RecoveryAssessment(
            id,
            deployment.Id,
            deployment.DeploymentFingerprint,
            originalPlan.Id,
            originalPlan.PlanFingerprint,
            deployment.SourceEnvironmentId,
            deployment.TargetEnvironmentId,
            deployment.TargetRemoteIdentity,
            baseline.SnapshotId,
            baseline.StateFingerprint,
            observed.SnapshotId,
            observed.StateFingerprint,
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            status,
            mode,
            actor.Trim(),
            started,
            completed,
            applied,
            unapplied,
            subsequent,
            conflicts,
            findings,
            recommended,
            summary,
            fingerprint);
    }

    private void ClassifySucceeded(
        PromotionStep planStep,
        SnapshotItem? baselineItem,
        SnapshotItem? observedItem,
        string? expectedFp,
        string? baselineFp,
        string? observedFp,
        List<RecoveryChange> applied,
        List<RecoveryChange> unapplied,
        List<RecoveryChange> conflicts,
        List<RecoveryFinding> findings,
        List<RecoveryRecommendedOperation> recommended)
    {
        string stableKey = planStep.DifferenceStableKey;

        switch (planStep.Operation)
        {
            case PlanOperation.Create:
            {
                if (observedItem is not null)
                {
                    applied.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Applied,
                        baselineFp,
                        expectedFp,
                        observedFp,
                        evidence: [RecoveryFindingCode.AppliedChange]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.AppliedChange,
                        RecoveryFindingSeverity.Info,
                        planStep.Kind,
                        stableKey,
                        "Present",
                        observedFp,
                        null,
                        $"Applied Create {planStep.DisplayName}; recommend RemoveCreated."));
                    Recommend(
                        recommended,
                        RecoveryOperation.RemoveCreated,
                        planStep,
                        canonicalData: null,
                        expectedFp,
                        baselineFp,
                        observedFp);
                }
                else
                {
                    // Already recovered / absent — residual unapplied from recovery perspective.
                    unapplied.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Unapplied,
                        baselineFp,
                        expectedFp,
                        observedFp: null,
                        evidence: ["Create already absent — no recovery needed."]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.UnappliedChange,
                        RecoveryFindingSeverity.Info,
                        planStep.Kind,
                        stableKey,
                        "Absent",
                        "Absent",
                        null,
                        $"Create {planStep.DisplayName} already absent; treated as recovered residual."));
                }

                break;
            }
            case PlanOperation.Update:
            {
                if (observedItem is null)
                {
                    conflicts.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Conflict,
                        baselineFp,
                        expectedFp,
                        observedFp: null,
                        evidence: [RecoveryFindingCode.TargetChangedAfterDeployment]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.TargetChangedAfterDeployment,
                        RecoveryFindingSeverity.Critical,
                        planStep.Kind,
                        stableKey,
                        expectedFp,
                        "Absent",
                        null,
                        $"Updated object {planStep.DisplayName} is missing from observed state."));
                    RecommendBlocked(recommended, planStep, expectedFp, baselineFp, null, "Observed object missing after Update.");
                    break;
                }

                bool matchesExpected = FingerprintsEqual(observedFp, expectedFp);
                bool matchesBaseline = FingerprintsEqual(observedFp, baselineFp);

                if (matchesExpected)
                {
                    applied.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Applied,
                        baselineFp,
                        expectedFp,
                        observedFp,
                        evidence: [RecoveryFindingCode.AppliedChange]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.AppliedChange,
                        RecoveryFindingSeverity.Info,
                        planStep.Kind,
                        stableKey,
                        expectedFp,
                        observedFp,
                        null,
                        $"Applied Update {planStep.DisplayName}; recommend RestoreModified to baseline."));
                    Recommend(
                        recommended,
                        RecoveryOperation.RestoreModified,
                        planStep,
                        canonicalData: baselineItem?.CanonicalData,
                        expectedFp,
                        baselineFp,
                        observedFp);
                }
                else if (matchesBaseline)
                {
                    unapplied.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Unapplied,
                        baselineFp,
                        expectedFp,
                        observedFp,
                        evidence: ["Already at baseline fingerprint."]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.UnappliedChange,
                        RecoveryFindingSeverity.Info,
                        planStep.Kind,
                        stableKey,
                        baselineFp,
                        observedFp,
                        null,
                        $"Update {planStep.DisplayName} already matches baseline; no restore needed."));
                }
                else
                {
                    conflicts.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Conflict,
                        baselineFp,
                        expectedFp,
                        observedFp,
                        evidence:
                        [
                            RecoveryFindingCode.TargetChangedAfterDeployment,
                            RecoveryFindingCode.OriginalObjectModified,
                        ]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.OriginalObjectModified,
                        RecoveryFindingSeverity.Critical,
                        planStep.Kind,
                        stableKey,
                        expectedFp,
                        observedFp,
                        null,
                        $"Conflict: {planStep.DisplayName} is in a third state (neither expected nor baseline)."));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.Conflict,
                        RecoveryFindingSeverity.Critical,
                        planStep.Kind,
                        stableKey,
                        expectedFp,
                        observedFp,
                        null,
                        $"Recovery blocked for {planStep.DisplayName} due to post-deployment modification."));
                    RecommendBlocked(
                        recommended,
                        planStep,
                        expectedFp,
                        baselineFp,
                        observedFp,
                        "Third-state conflict after Update.");
                }

                break;
            }
            case PlanOperation.Delete:
            {
                if (observedItem is null)
                {
                    applied.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Applied,
                        baselineFp,
                        expectedFingerprint: null,
                        observedFp: null,
                        evidence: [RecoveryFindingCode.AppliedChange]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.AppliedChange,
                        RecoveryFindingSeverity.Info,
                        planStep.Kind,
                        stableKey,
                        "Absent",
                        "Absent",
                        null,
                        $"Applied Delete {planStep.DisplayName}; recommend RestoreDeleted."));
                    Recommend(
                        recommended,
                        RecoveryOperation.RestoreDeleted,
                        planStep,
                        canonicalData: baselineItem?.CanonicalData,
                        expectedFp: baselineFp,
                        baselineFp,
                        observedFp: null);
                }
                else if (FingerprintsEqual(observedFp, baselineFp))
                {
                    unapplied.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Unapplied,
                        baselineFp,
                        expectedFingerprint: null,
                        observedFp,
                        evidence: ["Already restored to baseline fingerprint."]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.UnappliedChange,
                        RecoveryFindingSeverity.Info,
                        planStep.Kind,
                        stableKey,
                        baselineFp,
                        observedFp,
                        null,
                        $"Delete {planStep.DisplayName} already restored to baseline."));
                }
                else
                {
                    conflicts.Add(Change(
                        planStep,
                        RecoveryChangeClassification.Conflict,
                        baselineFp,
                        expectedFingerprint: null,
                        observedFp,
                        evidence: [RecoveryFindingCode.TargetChangedAfterDeployment]));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.TargetChangedAfterDeployment,
                        RecoveryFindingSeverity.Critical,
                        planStep.Kind,
                        stableKey,
                        "Absent or baseline",
                        observedFp,
                        null,
                        $"Conflict: deleted object {planStep.DisplayName} is present with a non-baseline fingerprint."));
                    findings.Add(new RecoveryFinding(
                        RecoveryFindingCode.Conflict,
                        RecoveryFindingSeverity.Critical,
                        planStep.Kind,
                        stableKey,
                        baselineFp,
                        observedFp,
                        null,
                        $"Recovery blocked for {planStep.DisplayName} after Delete conflict."));
                    RecommendBlocked(
                        recommended,
                        planStep,
                        expectedFp: null,
                        baselineFp,
                        observedFp,
                        "Present with non-baseline fingerprint after Delete.");
                }

                break;
            }
            default:
                unapplied.Add(Change(
                    planStep,
                    RecoveryChangeClassification.Unapplied,
                    baselineFp,
                    expectedFp,
                    observedFp,
                    evidence: ["NoOp"]));
                break;
        }
    }

    private static void Recommend(
        List<RecoveryRecommendedOperation> recommended,
        RecoveryOperation operation,
        PromotionStep planStep,
        string? canonicalData,
        string? expectedFp,
        string? baselineFp,
        string? observedFp)
    {
        recommended.Add(new RecoveryRecommendedOperation(
            operation,
            planStep.Kind,
            planStep.SourceIdentity ?? planStep.TargetIdentity ?? planStep.DifferenceStableKey,
            planStep.DisplayName,
            planStep.DifferenceStableKey,
            canonicalData,
            expectedFp,
            baselineFp,
            observedFp,
            planStep.DependencyStepStableKeys));
    }

    private static void RecommendBlocked(
        List<RecoveryRecommendedOperation> recommended,
        PromotionStep planStep,
        string? expectedFp,
        string? baselineFp,
        string? observedFp,
        string reason)
    {
        recommended.Add(new RecoveryRecommendedOperation(
            RecoveryOperation.Blocked,
            planStep.Kind,
            planStep.SourceIdentity ?? planStep.TargetIdentity ?? planStep.DifferenceStableKey,
            planStep.DisplayName,
            planStep.DifferenceStableKey,
            canonicalData: null,
            expectedFp,
            baselineFp,
            observedFp,
            planStep.DependencyStepStableKeys,
            reason));
    }

    private static RecoveryChange Change(
        PromotionStep planStep,
        RecoveryChangeClassification classification,
        string? baselineFp,
        string? expectedFingerprint,
        string? observedFp,
        IReadOnlyList<string>? evidence = null) =>
        new(
            planStep.Kind,
            planStep.DifferenceStableKey,
            planStep.DisplayName,
            planStep.Operation,
            classification,
            baselineFp,
            expectedFingerprint,
            observedFp,
            evidence: evidence);

    private static bool MatchesExpected(PromotionStep planStep, SnapshotItem? observed, string? expectedFp)
    {
        return planStep.Operation switch
        {
            PlanOperation.Create => observed is not null
                                    && (expectedFp is null || FingerprintsEqual(observed.Fingerprint, expectedFp)),
            PlanOperation.Update => observed is not null && FingerprintsEqual(observed.Fingerprint, expectedFp),
            PlanOperation.Delete => observed is null,
            _ => false,
        };
    }

    private static string? ResolveExpectedFingerprint(
        PromotionStep planStep,
        IReadOnlyDictionary<string, SnapshotItem> sourceByKey,
        EnvironmentSnapshot? sourceSnapshot)
    {
        string? fromPost = planStep.Postconditions
            .FirstOrDefault(p => p.Code == "SemanticStateMatchesSource")?.Evidence;
        if (!string.IsNullOrWhiteSpace(fromPost))
        {
            return fromPost;
        }

        if (planStep.Operation == PlanOperation.Delete)
        {
            return null;
        }

        if (sourceByKey.TryGetValue(planStep.DifferenceStableKey, out SnapshotItem? byKey))
        {
            return byKey.Fingerprint;
        }

        if (!string.IsNullOrWhiteSpace(planStep.SourceIdentity)
            && sourceByKey.TryGetValue(planStep.SourceIdentity, out SnapshotItem? bySource))
        {
            return bySource.Fingerprint;
        }

        if (sourceSnapshot is null)
        {
            return null;
        }

        return sourceSnapshot.Items.FirstOrDefault(i =>
            string.Equals(i.StableKey, planStep.DifferenceStableKey, StringComparison.Ordinal)
            || string.Equals(i.StableKey, planStep.SourceIdentity, StringComparison.Ordinal))?.Fingerprint;
    }

    private static bool IsPlannedKey(EnvironmentDifference diff, HashSet<string> plannedKeys) =>
        plannedKeys.Contains(diff.StableKey)
        || (diff.Source is not null && plannedKeys.Contains(diff.Source.StableKey))
        || (diff.Target is not null && plannedKeys.Contains(diff.Target.StableKey));

    private static Dictionary<string, SnapshotItem> IndexByStableKey(EnvironmentSnapshot snapshot) =>
        snapshot.Items
            .GroupBy(i => i.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

    private static bool FingerprintsEqual(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left)
        && !string.IsNullOrWhiteSpace(right)
        && string.Equals(left, right, StringComparison.Ordinal);

    private static RecoveryAssessment Failed(
        Guid id,
        Deployment deployment,
        PromotionPlan plan,
        EnvironmentSnapshot? baseline,
        EnvironmentSnapshot? observed,
        string actor,
        DateTimeOffset started,
        DateTimeOffset completed,
        RecoveryMode mode,
        string code,
        string message)
    {
        var findings = new[]
        {
            new RecoveryFinding(
                code,
                RecoveryFindingSeverity.Critical,
                null,
                deployment.TargetRemoteIdentity,
                null,
                null,
                null,
                message),
        };
        var summary = new RecoveryAssessmentSummary(0, 0, 0, 0, 1, 0, 0);
        string fp = RecoveryAssessmentFingerprint.Compute(
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            deployment.DeploymentFingerprint,
            plan.PlanFingerprint,
            baseline?.StateFingerprint,
            observed?.StateFingerprint,
            RecoveryAssessmentStatus.Failed,
            mode,
            summary,
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            findings,
            Array.Empty<RecoveryRecommendedOperation>());

        return new RecoveryAssessment(
            id,
            deployment.Id,
            deployment.DeploymentFingerprint,
            plan.Id,
            plan.PlanFingerprint,
            deployment.SourceEnvironmentId,
            deployment.TargetEnvironmentId,
            deployment.TargetRemoteIdentity,
            baseline?.SnapshotId,
            baseline?.StateFingerprint,
            observed?.SnapshotId,
            observed?.StateFingerprint,
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            RecoveryAssessmentStatus.Failed,
            mode,
            actor.Trim(),
            started,
            completed,
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            findings,
            Array.Empty<RecoveryRecommendedOperation>(),
            summary,
            fp,
            message);
    }
}

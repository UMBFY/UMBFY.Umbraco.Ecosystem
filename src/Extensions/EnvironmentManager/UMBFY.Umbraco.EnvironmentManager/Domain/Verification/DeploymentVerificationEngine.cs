using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

/// <summary>
/// Pure post-promotion verification engine.
/// Consumes ENV-09 deployment + ENV-07 plan + ENV-02 observed snapshot.
/// Reuses ENV-03 comparison and ENV-05 dependency semantics.
/// Does not mutate environments, query Umbraco, or call HTTP.
/// </summary>
public sealed class DeploymentVerificationEngine
{
    private readonly SnapshotComparisonEngine _comparison;

    public DeploymentVerificationEngine(SnapshotComparisonEngine? comparison = null)
    {
        _comparison = comparison ?? new SnapshotComparisonEngine();
    }

    public DeploymentVerification Verify(
        Deployment deployment,
        PromotionPlan plan,
        EnvironmentSnapshot plannedTargetBaseline,
        EnvironmentSnapshot observedTarget,
        EnvironmentSnapshot? sourceSnapshot,
        DependencyAnalysis observedDependencies,
        string? currentTargetIdentity,
        string actor,
        Guid? verificationId = null,
        DateTimeOffset? startedUtc = null,
        DateTimeOffset? completedUtc = null)
    {
        Ensure.NotNull(deployment, nameof(deployment));
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotNull(plannedTargetBaseline, nameof(plannedTargetBaseline));
        Ensure.NotNull(observedTarget, nameof(observedTarget));
        Ensure.NotNull(observedDependencies, nameof(observedDependencies));
        Ensure.NotEmpty(actor, nameof(actor));

        DateTimeOffset started = startedUtc ?? DateTimeOffset.UtcNow;
        Guid id = verificationId ?? Guid.NewGuid();

        if (!string.Equals(deployment.PlanFingerprint, plan.PlanFingerprint, StringComparison.Ordinal))
        {
            return Failed(
                id, deployment, plan, plannedTargetBaseline, observedTarget, actor, started,
                VerificationFailureCode.PlanFingerprintMismatch, "PlanFingerprintMismatch");
        }

        if (!string.IsNullOrWhiteSpace(deployment.TargetRemoteIdentity)
            && !string.IsNullOrWhiteSpace(currentTargetIdentity)
            && !string.Equals(deployment.TargetRemoteIdentity, currentTargetIdentity, StringComparison.Ordinal))
        {
            return Failed(
                id, deployment, plan, plannedTargetBaseline, observedTarget, actor, started,
                VerificationFailureCode.TargetIdentityMismatch,
                $"TargetIdentityMismatch: planned '{deployment.TargetRemoteIdentity}', current '{currentTargetIdentity}'.");
        }

        if (observedTarget.Status != SnapshotCaptureStatus.Completed)
        {
            return Failed(
                id, deployment, plan, plannedTargetBaseline, observedTarget, actor, started,
                VerificationFailureCode.SnapshotIncomplete, "Observed snapshot is not Completed.");
        }

        // No mutation occurred — incomplete, not a destination mismatch.
        if (deployment.SucceededSteps == 0
            && deployment.Status is DeploymentStatus.Failed or DeploymentStatus.Cancelled)
        {
            var emptySummary = new VerificationSummary(
                deployment.Steps.Count, 0, 0, deployment.Steps.Count, 0, 0, 0, 0, 0, 0, 0, 0);
            StepVerification[] notExecutedSteps = deployment.Steps
                .Select(s => new StepVerification(
                    s.Id, s.PlanStepId, s.PlanStepFingerprint, s.Sequence, s.Operation, s.Kind, s.Identity, s.DisplayName,
                    expectedState: null, observedState: null, StepVerificationStatus.NotExecuted,
                    evidence: ["Deployment failed or cancelled before mutation."]))
                .ToArray();
            string fp = VerificationFingerprint.Compute(
                VerificationSchemaVersion.CurrentLabel,
                VerificationPolicyVersion.CurrentLabel,
                deployment.DeploymentFingerprint,
                plan.PlanFingerprint,
                plan.ExpectedTargetStateDescriptor,
                observedTarget.StateFingerprint,
                VerificationStatus.Incomplete,
                emptySummary,
                notExecutedSteps,
                Array.Empty<UnexpectedChange>(),
                Array.Empty<VerificationFinding>());
            return new DeploymentVerification(
                id, deployment.Id, deployment.DeploymentFingerprint, plan.Id, plan.PlanFingerprint,
                deployment.SourceEnvironmentId, deployment.TargetEnvironmentId, deployment.TargetRemoteIdentity,
                plannedTargetBaseline.SnapshotId, plannedTargetBaseline.StateFingerprint,
                observedTarget.SnapshotId, observedTarget.StateFingerprint,
                plan.ExpectedTargetStateDescriptor,
                VerificationSchemaVersion.CurrentLabel, VerificationPolicyVersion.CurrentLabel,
                VerificationStatus.Incomplete, actor.Trim(), started, observedTarget.CapturedUtc,
                completedUtc ?? DateTimeOffset.UtcNow, notExecutedSteps, Array.Empty<UnexpectedChange>(),
                Array.Empty<VerificationFinding>(), emptySummary, fp);
        }

        Dictionary<string, SnapshotItem> observedByKey = observedTarget.Items
            .GroupBy(i => i.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        Dictionary<Guid, PromotionStep> planStepsById = plan.Steps.ToDictionary(s => s.Id);
        var stepResults = new List<StepVerification>(deployment.Steps.Count);
        var findings = new List<VerificationFinding>();

        foreach (DeploymentStep depStep in deployment.Steps.OrderBy(s => s.Sequence))
        {
            planStepsById.TryGetValue(depStep.PlanStepId, out PromotionStep? planStep);
            if (depStep.Status is DeploymentStepStatus.Skipped
                or DeploymentStepStatus.Cancelled
                or DeploymentStepStatus.Pending
                or DeploymentStepStatus.Validating)
            {
                stepResults.Add(new StepVerification(
                    depStep.Id, depStep.PlanStepId, depStep.PlanStepFingerprint, depStep.Sequence,
                    depStep.Operation, depStep.Kind, depStep.Identity, depStep.DisplayName,
                    expectedState: null, observedState: null, StepVerificationStatus.NotExecuted,
                    evidence: [$"Deployment step status: {depStep.Status}"]));
                continue;
            }

            if (planStep is null)
            {
                stepResults.Add(new StepVerification(
                    depStep.Id, depStep.PlanStepId, depStep.PlanStepFingerprint, depStep.Sequence,
                    depStep.Operation, depStep.Kind, depStep.Identity, depStep.DisplayName,
                    null, null, StepVerificationStatus.Unverifiable,
                    evidence: ["Plan step missing from persisted plan."]));
                findings.Add(new VerificationFinding(
                    "PlanStepMissing", VerificationFindingSeverity.Error, depStep.Kind, depStep.Identity,
                    null, null, null, "Deployment step has no matching plan step."));
                continue;
            }

            stepResults.Add(VerifyStep(depStep, planStep, observedByKey, sourceSnapshot, findings));
        }

        // Unexpected changes: baseline target vs observed, minus planned stable keys.
        var plannedKeys = new HashSet<string>(
            plan.Steps.Select(s => s.DifferenceStableKey),
            StringComparer.Ordinal);
        EnvironmentComparison baselineVsObserved = _comparison.Compare(plannedTargetBaseline, observedTarget);
        var unexpected = new List<UnexpectedChange>();
        foreach (EnvironmentDifference diff in baselineVsObserved.Differences
                     .Where(d => d.State is not DifferenceState.Unchanged)
                     .OrderBy(d => d.StableKey, StringComparer.Ordinal))
        {
            if (plannedKeys.Contains(diff.StableKey)
                || (diff.Source is not null && plannedKeys.Contains(diff.Source.StableKey))
                || (diff.Target is not null && plannedKeys.Contains(diff.Target.StableKey)))
            {
                continue;
            }

            UnexpectedChangeKind kind = diff.State switch
            {
                // Compare(baseline, observed): Added on source(baseline)-only means removed from observed.
                DifferenceState.Added => UnexpectedChangeKind.UnexpectedRemoved,
                DifferenceState.Removed => UnexpectedChangeKind.UnexpectedAdded,
                DifferenceState.Modified => UnexpectedChangeKind.UnexpectedModified,
                _ => UnexpectedChangeKind.UnexpectedModified,
            };

            // Direction clarification for ENV-03: Source=desired(baseline), Target=observed.
            // Added = in baseline only → disappeared from observed → UnexpectedRemoved
            // Removed = in observed only → appeared → UnexpectedAdded
            unexpected.Add(new UnexpectedChange(
                kind,
                diff.Kind,
                diff.StableKey,
                diff.Name,
                diff.SourceFingerprint,
                diff.TargetFingerprint,
                evidence: [$"DifferenceState={diff.State}", $"LogicalIdentity={diff.LogicalIdentity}"]));

            findings.Add(new VerificationFinding(
                kind.ToString(),
                VerificationFindingSeverity.Error,
                diff.Kind,
                diff.StableKey,
                diff.SourceFingerprint,
                diff.TargetFingerprint,
                fieldPath: null,
                message: $"Unexpected managed-state change: {kind} {diff.Name}.",
                evidence: [$"Not part of approved plan {plan.PlanFingerprint[..Math.Min(12, plan.PlanFingerprint.Length)]}…"]));
        }

        // Dependency verification for executed Create/Update steps.
        int dependencyIssues = 0;
        foreach (PromotionStep planStep in plan.Steps.OrderBy(s => s.Sequence))
        {
            DeploymentStep? depStep = deployment.Steps.FirstOrDefault(s => s.PlanStepId == planStep.Id);
            if (depStep?.Status != DeploymentStepStatus.Succeeded)
            {
                continue;
            }

            if (planStep.Operation is not (PlanOperation.Create or PlanOperation.Update))
            {
                continue;
            }

            foreach (string depKey in planStep.DependencyStepStableKeys.OrderBy(k => k, StringComparer.Ordinal))
            {
                bool present = observedByKey.ContainsKey(depKey)
                               || observedDependencies.Nodes.Any(n =>
                                   string.Equals(n.StableKey, depKey, StringComparison.Ordinal));
                bool edgeResolves = observedDependencies.Edges.Any(e =>
                    string.Equals(e.FromStableKey, planStep.DifferenceStableKey, StringComparison.Ordinal)
                    && string.Equals(e.ToStableKey, depKey, StringComparison.Ordinal)
                    && e.Resolution == DependencyResolution.Resolved);

                if (!present)
                {
                    dependencyIssues++;
                    findings.Add(new VerificationFinding(
                        "BrokenDependency",
                        VerificationFindingSeverity.Critical,
                        planStep.Kind,
                        planStep.DifferenceStableKey,
                        expected: depKey,
                        observed: "Missing",
                        fieldPath: null,
                        message: $"Broken dependency: {planStep.DisplayName} requires {depKey}.",
                        evidence: ["ENV-05 dependency verification"]));
                }
                else if (!edgeResolves
                         && observedDependencies.Edges.Any(e =>
                             string.Equals(e.FromStableKey, planStep.DifferenceStableKey, StringComparison.Ordinal)
                             && string.Equals(e.ToStableKey, depKey, StringComparison.Ordinal)))
                {
                    dependencyIssues++;
                    findings.Add(new VerificationFinding(
                        "UnresolvedDependency",
                        VerificationFindingSeverity.Error,
                        planStep.Kind,
                        planStep.DifferenceStableKey,
                        expected: "Resolved",
                        observed: "Unresolved",
                        fieldPath: null,
                        message: $"Dependency edge unresolved: {planStep.DifferenceStableKey} → {depKey}."));
                }
            }
        }

        int matched = stepResults.Count(s => s.Status == StepVerificationStatus.Matched);
        int mismatched = stepResults.Count(s =>
            s.Status is StepVerificationStatus.Mismatch
                or StepVerificationStatus.NotFound
                or StepVerificationStatus.UnexpectedPresent);
        int notExecuted = stepResults.Count(s => s.Status == StepVerificationStatus.NotExecuted);
        int unverifiable = stepResults.Count(s => s.Status == StepVerificationStatus.Unverifiable);
        int unexpectedAdded = unexpected.Count(u => u.Kind == UnexpectedChangeKind.UnexpectedAdded);
        int unexpectedModified = unexpected.Count(u => u.Kind == UnexpectedChangeKind.UnexpectedModified);
        int unexpectedRemoved = unexpected.Count(u => u.Kind == UnexpectedChangeKind.UnexpectedRemoved);
        int warnings = findings.Count(f => f.Severity == VerificationFindingSeverity.Warning);
        int errors = findings.Count(f => f.Severity is VerificationFindingSeverity.Error or VerificationFindingSeverity.Critical);

        var summary = new VerificationSummary(
            deployment.Steps.Count,
            matched,
            mismatched,
            notExecuted,
            unverifiable,
            unexpectedAdded,
            unexpectedModified,
            unexpectedRemoved,
            dependencyIssues,
            driftFindings: 0,
            warnings,
            errors);

        bool materialMismatch = mismatched > 0 || dependencyIssues > 0
            || unexpectedAdded > 0 || unexpectedModified > 0 || unexpectedRemoved > 0;
        bool partial = notExecuted > 0
                       || deployment.Status is DeploymentStatus.PartiallyApplied
                           or DeploymentStatus.Cancelled
                           or DeploymentStatus.RecoveryRequired;

        VerificationStatus status;
        if (materialMismatch && !partial)
        {
            status = VerificationStatus.Mismatch;
        }
        else if (materialMismatch && partial)
        {
            status = VerificationStatus.Incomplete;
        }
        else if (partial)
        {
            status = VerificationStatus.Incomplete;
        }
        else if (warnings > 0 || unverifiable > 0)
        {
            status = VerificationStatus.VerifiedWithWarnings;
        }
        else
        {
            status = VerificationStatus.Verified;
        }

        // Never average away required-state failure.
        if (mismatched > 0 || dependencyIssues > 0)
        {
            status = partial ? VerificationStatus.Incomplete : VerificationStatus.Mismatch;
        }

        string fingerprint = VerificationFingerprint.Compute(
            VerificationSchemaVersion.CurrentLabel,
            VerificationPolicyVersion.CurrentLabel,
            deployment.DeploymentFingerprint,
            plan.PlanFingerprint,
            plan.ExpectedTargetStateDescriptor,
            observedTarget.StateFingerprint,
            status,
            summary,
            stepResults,
            unexpected,
            findings);

        return new DeploymentVerification(
            id,
            deployment.Id,
            deployment.DeploymentFingerprint,
            plan.Id,
            plan.PlanFingerprint,
            deployment.SourceEnvironmentId,
            deployment.TargetEnvironmentId,
            deployment.TargetRemoteIdentity,
            plannedTargetBaseline.SnapshotId,
            plannedTargetBaseline.StateFingerprint,
            observedTarget.SnapshotId,
            observedTarget.StateFingerprint,
            plan.ExpectedTargetStateDescriptor,
            VerificationSchemaVersion.CurrentLabel,
            VerificationPolicyVersion.CurrentLabel,
            status,
            actor.Trim(),
            started,
            observedTarget.CapturedUtc,
            completedUtc ?? DateTimeOffset.UtcNow,
            stepResults,
            unexpected,
            findings,
            summary,
            fingerprint);
    }

    private static StepVerification VerifyStep(
        DeploymentStep depStep,
        PromotionStep planStep,
        IReadOnlyDictionary<string, SnapshotItem> observedByKey,
        EnvironmentSnapshot? sourceSnapshot,
        List<VerificationFinding> findings)
    {
        string stableKey = planStep.DifferenceStableKey;
        observedByKey.TryGetValue(stableKey, out SnapshotItem? observed);
        // Alias fallback
        if (observed is null && !string.IsNullOrWhiteSpace(planStep.LogicalIdentity))
        {
            string alias = planStep.LogicalIdentity.Contains(':')
                ? planStep.LogicalIdentity[(planStep.LogicalIdentity.IndexOf(':') + 1)..]
                : planStep.LogicalIdentity;
            observed = observedByKey.Values.FirstOrDefault(i =>
                string.Equals(i.LogicalAlias, alias, StringComparison.OrdinalIgnoreCase)
                || string.Equals(i.StableKey, planStep.SourceIdentity, StringComparison.Ordinal)
                || string.Equals(i.StableKey, planStep.TargetIdentity, StringComparison.Ordinal));
        }

        string? expectedFp = planStep.Postconditions
            .FirstOrDefault(p => p.Code == "SemanticStateMatchesSource")?.Evidence;
        if (expectedFp is null && sourceSnapshot is not null)
        {
            expectedFp = sourceSnapshot.Items.FirstOrDefault(i =>
                string.Equals(i.StableKey, stableKey, StringComparison.Ordinal)
                || string.Equals(i.StableKey, planStep.SourceIdentity, StringComparison.Ordinal))?.Fingerprint;
        }

        switch (planStep.Operation)
        {
            case PlanOperation.Create:
            {
                if (observed is null)
                {
                    findings.Add(Finding("CreateNotFound", planStep, "Present", "Absent", null));
                    return Step(depStep, planStep, "Present+" + (expectedFp ?? "?"), "Absent", StepVerificationStatus.NotFound);
                }

                if (!string.IsNullOrWhiteSpace(expectedFp)
                    && !string.Equals(observed.Fingerprint, expectedFp, StringComparison.Ordinal))
                {
                    findings.Add(Finding("CreateStateMismatch", planStep, expectedFp, observed.Fingerprint, null));
                    return Step(depStep, planStep, expectedFp, observed.Fingerprint, StepVerificationStatus.Mismatch,
                        differences: [$"fingerprint:{expectedFp}->{observed.Fingerprint}"]);
                }

                return Step(depStep, planStep, expectedFp ?? "Present", observed.Fingerprint, StepVerificationStatus.Matched);
            }
            case PlanOperation.Update:
            {
                if (observed is null)
                {
                    findings.Add(Finding("UpdateNotFound", planStep, "Present", "Absent", null));
                    return Step(depStep, planStep, expectedFp ?? "Present", "Absent", StepVerificationStatus.NotFound);
                }

                if (!string.IsNullOrWhiteSpace(expectedFp)
                    && !string.Equals(observed.Fingerprint, expectedFp, StringComparison.Ordinal))
                {
                    findings.Add(Finding("UpdateStateMismatch", planStep, expectedFp, observed.Fingerprint, null));
                    return Step(depStep, planStep, expectedFp, observed.Fingerprint, StepVerificationStatus.Mismatch,
                        differences: [$"fingerprint:{expectedFp}->{observed.Fingerprint}"]);
                }

                return Step(depStep, planStep, expectedFp ?? "Present", observed.Fingerprint, StepVerificationStatus.Matched);
            }
            case PlanOperation.Delete:
            {
                if (observed is not null)
                {
                    findings.Add(Finding("DeleteStillPresent", planStep, "Absent", "Present", null));
                    return Step(depStep, planStep, "Absent", observed.Fingerprint, StepVerificationStatus.UnexpectedPresent);
                }

                return Step(depStep, planStep, "Absent", "Absent", StepVerificationStatus.Matched);
            }
            default:
                return Step(depStep, planStep, null, null, StepVerificationStatus.Matched, evidence: ["NoOp"]);
        }
    }

    private static VerificationFinding Finding(
        string code,
        PromotionStep step,
        string? expected,
        string? observed,
        string? fieldPath) =>
        new(
            code,
            VerificationFindingSeverity.Critical,
            step.Kind,
            step.DifferenceStableKey,
            expected,
            observed,
            fieldPath,
            $"{code} for {step.Operation} {step.DisplayName}.");

    private static StepVerification Step(
        DeploymentStep depStep,
        PromotionStep planStep,
        string? expected,
        string? observed,
        StepVerificationStatus status,
        IReadOnlyList<string>? differences = null,
        IReadOnlyList<string>? evidence = null) =>
        new(
            depStep.Id,
            planStep.Id,
            planStep.Fingerprint,
            depStep.Sequence,
            planStep.Operation,
            planStep.Kind,
            depStep.Identity,
            planStep.DisplayName,
            expected,
            observed,
            status,
            differences,
            evidence);

    private static DeploymentVerification Failed(
        Guid id,
        Deployment deployment,
        PromotionPlan plan,
        EnvironmentSnapshot plannedTargetBaseline,
        EnvironmentSnapshot? observedTarget,
        string actor,
        DateTimeOffset started,
        VerificationFailureCode code,
        string message)
    {
        var summary = new VerificationSummary(deployment.Steps.Count, 0, 0, 0, deployment.Steps.Count, 0, 0, 0, 0, 0, 0, 1);
        var findings = new[]
        {
            new VerificationFinding(
                code.ToString(),
                VerificationFindingSeverity.Critical,
                null,
                deployment.TargetRemoteIdentity,
                null,
                null,
                null,
                message),
        };
        string observedFp = observedTarget?.StateFingerprint ?? string.Empty;
        string fp = VerificationFingerprint.Compute(
            VerificationSchemaVersion.CurrentLabel,
            VerificationPolicyVersion.CurrentLabel,
            deployment.DeploymentFingerprint,
            plan.PlanFingerprint,
            plan.ExpectedTargetStateDescriptor,
            observedFp,
            VerificationStatus.Failed,
            summary,
            Array.Empty<StepVerification>(),
            Array.Empty<UnexpectedChange>(),
            findings);

        return new DeploymentVerification(
            id,
            deployment.Id,
            deployment.DeploymentFingerprint,
            plan.Id,
            plan.PlanFingerprint,
            deployment.SourceEnvironmentId,
            deployment.TargetEnvironmentId,
            deployment.TargetRemoteIdentity,
            plannedTargetBaseline.SnapshotId,
            plannedTargetBaseline.StateFingerprint,
            observedTarget?.SnapshotId,
            observedTarget?.StateFingerprint,
            plan.ExpectedTargetStateDescriptor,
            VerificationSchemaVersion.CurrentLabel,
            VerificationPolicyVersion.CurrentLabel,
            VerificationStatus.Failed,
            actor.Trim(),
            started,
            observedTarget?.CapturedUtc,
            DateTimeOffset.UtcNow,
            Array.Empty<StepVerification>(),
            Array.Empty<UnexpectedChange>(),
            findings,
            summary,
            fp,
            code,
            message);
    }
}

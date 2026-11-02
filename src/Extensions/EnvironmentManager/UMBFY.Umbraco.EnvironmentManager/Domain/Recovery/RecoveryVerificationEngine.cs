using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Pure post-recovery verification.
/// Checks each recovery plan step against the observed post-recovery snapshot.
/// Does not mutate environments, query Umbraco, or call HTTP.
/// </summary>
public sealed class RecoveryVerificationEngine
{
    public RecoveryVerification Verify(
        RecoveryExecution execution,
        RecoveryPlan plan,
        EnvironmentSnapshot observed,
        DateTimeOffset? startedUtc = null)
    {
        Ensure.NotNull(execution, nameof(execution));
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotNull(observed, nameof(observed));

        DateTimeOffset started = startedUtc ?? DateTimeOffset.UtcNow;
        Guid id = Guid.NewGuid();
        DateTimeOffset completed = DateTimeOffset.UtcNow;

        if (observed.Status != SnapshotCaptureStatus.Completed)
        {
            var incompleteFindings = new[]
            {
                new RecoveryFinding(
                    RecoveryFindingCode.SnapshotIntegrityFailure,
                    RecoveryFindingSeverity.Error,
                    null,
                    null,
                    "Completed",
                    observed.Status.ToString(),
                    null,
                    "Post-recovery observed snapshot is not Completed."),
            };
            string incompleteFp = RecoveryVerification.ComputeFingerprint(
                execution.Id,
                VerificationStatus.Incomplete,
                observed.SnapshotId,
                Array.Empty<RecoveryStepVerification>(),
                incompleteFindings);
            return new RecoveryVerification(
                id,
                execution.Id,
                VerificationStatus.Incomplete,
                observed.SnapshotId,
                incompleteFp,
                Array.Empty<RecoveryStepVerification>(),
                incompleteFindings,
                "Incomplete: observed snapshot not Completed.",
                started,
                completed);
        }

        Dictionary<string, SnapshotItem> byKey = observed.Items
            .GroupBy(i => i.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var stepResults = new List<RecoveryStepVerification>();
        var findings = new List<RecoveryFinding>();
        int matched = 0;
        int mismatched = 0;
        int skipped = 0;

        foreach (RecoveryPlanStep step in plan.Steps.OrderBy(s => s.Sequence))
        {
            if (step.Operation is RecoveryOperation.NoOp)
            {
                skipped++;
                stepResults.Add(new RecoveryStepVerification(
                    step.Id,
                    step.Fingerprint,
                    step.Sequence,
                    step.Operation,
                    step.Kind,
                    step.Identity,
                    step.DisplayName,
                    expectedState: "NoOp",
                    observedState: "NoOp",
                    StepVerificationStatus.Matched,
                    evidence: ["NoOp"]));
                matched++;
                continue;
            }

            if (step.Operation is RecoveryOperation.Blocked)
            {
                mismatched++;
                stepResults.Add(new RecoveryStepVerification(
                    step.Id,
                    step.Fingerprint,
                    step.Sequence,
                    step.Operation,
                    step.Kind,
                    step.Identity,
                    step.DisplayName,
                    expectedState: "NotBlocked",
                    observedState: step.BlockedReason ?? "Blocked",
                    StepVerificationStatus.Mismatch,
                    differences: ["Blocked step was included in plan."],
                    evidence: [step.BlockedReason ?? "Blocked"]));
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.UnsupportedRestoreOperation,
                    RecoveryFindingSeverity.Error,
                    step.Kind,
                    step.Identity,
                    "Executable",
                    "Blocked",
                    null,
                    step.BlockedReason ?? "Blocked recovery step."));
                continue;
            }

            SnapshotItem? item = byKey.TryGetValue(step.StableKey, out SnapshotItem? byStable)
                ? byStable
                : observed.Items.FirstOrDefault(i =>
                    string.Equals(i.StableKey, step.Identity, StringComparison.Ordinal)
                    || (!string.IsNullOrWhiteSpace(i.LogicalAlias)
                        && string.Equals(i.LogicalAlias, step.Identity, StringComparison.OrdinalIgnoreCase)));

            StepVerificationStatus status;
            string? expected;
            string? observedState;
            var differences = new List<string>();

            switch (step.Operation)
            {
                case RecoveryOperation.RestoreDeleted:
                case RecoveryOperation.RestoreModified:
                {
                    // ExpectedFingerprint is the pre-recovery applied/source fingerprint used during
                    // assessment. Post-recovery success means matching the baseline (pre-deployment) state.
                    expected = step.BaselineFingerprint ?? step.ExpectedFingerprint;
                    if (item is null)
                    {
                        status = StepVerificationStatus.Mismatch;
                        observedState = "Absent";
                        differences.Add("Expected item present after restore.");
                    }
                    else if (!string.IsNullOrWhiteSpace(expected)
                             && !string.Equals(item.Fingerprint, expected, StringComparison.OrdinalIgnoreCase))
                    {
                        status = StepVerificationStatus.Mismatch;
                        observedState = item.Fingerprint;
                        differences.Add($"Fingerprint mismatch: expected '{expected}', observed '{item.Fingerprint}'.");
                    }
                    else
                    {
                        status = StepVerificationStatus.Matched;
                        observedState = item.Fingerprint;
                    }

                    break;
                }
                case RecoveryOperation.RemoveCreated:
                {
                    expected = "Absent";
                    if (item is not null)
                    {
                        status = StepVerificationStatus.Mismatch;
                        observedState = item.Fingerprint;
                        differences.Add("Expected item absent after RemoveCreated.");
                    }
                    else
                    {
                        status = StepVerificationStatus.Matched;
                        observedState = "Absent";
                    }

                    break;
                }
                default:
                    status = StepVerificationStatus.Unverifiable;
                    expected = null;
                    observedState = item?.Fingerprint;
                    differences.Add($"Unsupported recovery operation {step.Operation}.");
                    break;
            }

            if (status == StepVerificationStatus.Matched)
            {
                matched++;
            }
            else if (status == StepVerificationStatus.Mismatch)
            {
                mismatched++;
                findings.Add(new RecoveryFinding(
                    RecoveryFindingCode.Conflict,
                    RecoveryFindingSeverity.Error,
                    step.Kind,
                    step.Identity,
                    expected,
                    observedState,
                    null,
                    differences.FirstOrDefault() ?? "Recovery step mismatch."));
            }

            stepResults.Add(new RecoveryStepVerification(
                step.Id,
                step.Fingerprint,
                step.Sequence,
                step.Operation,
                step.Kind,
                step.Identity,
                step.DisplayName,
                expected,
                observedState,
                status,
                differences,
                evidence: item is null ? ["absent"] : [$"fp:{item.Fingerprint}"]));
        }

        VerificationStatus overall = mismatched > 0
            ? VerificationStatus.Mismatch
            : findings.Any(f => f.Severity is RecoveryFindingSeverity.Error or RecoveryFindingSeverity.Critical)
                ? VerificationStatus.Failed
                : VerificationStatus.Verified;

        string summary =
            $"matched={matched};mismatched={mismatched};skipped={skipped};findings={findings.Count}";
        string fingerprint = RecoveryVerification.ComputeFingerprint(
            execution.Id,
            overall,
            observed.SnapshotId,
            stepResults,
            findings);

        return new RecoveryVerification(
            id,
            execution.Id,
            overall,
            observed.SnapshotId,
            fingerprint,
            stepResults,
            findings,
            summary,
            started,
            completed);
    }
}

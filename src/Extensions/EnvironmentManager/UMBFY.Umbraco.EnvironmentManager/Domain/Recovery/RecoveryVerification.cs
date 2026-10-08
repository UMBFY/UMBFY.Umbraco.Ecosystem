using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Post-recovery verification artifact stored on <see cref="RecoveryExecution"/>.
/// </summary>
public sealed class RecoveryVerification
{
    public RecoveryVerification(
        Guid id,
        Guid executionId,
        VerificationStatus status,
        Guid observedSnapshotId,
        string fingerprint,
        IReadOnlyList<RecoveryStepVerification> stepResults,
        IReadOnlyList<RecoveryFinding> findings,
        string summary,
        DateTimeOffset startedUtc,
        DateTimeOffset completedUtc)
    {
        Id = id;
        ExecutionId = executionId;
        Status = status;
        ObservedSnapshotId = observedSnapshotId;
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        StepResults = (stepResults ?? Array.Empty<RecoveryStepVerification>())
            .OrderBy(s => s.Sequence)
            .ThenBy(s => s.PlanStepFingerprint, StringComparer.Ordinal)
            .ToArray();
        Findings = (findings ?? Array.Empty<RecoveryFinding>())
            .OrderBy(f => f.Code, StringComparer.Ordinal)
            .ThenBy(f => f.Identity ?? string.Empty, StringComparer.Ordinal)
            .ToArray();
        Summary = summary ?? string.Empty;
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
    }

    public Guid Id { get; }
    public Guid ExecutionId { get; }
    public VerificationStatus Status { get; }
    public Guid ObservedSnapshotId { get; }
    public string Fingerprint { get; }
    public IReadOnlyList<RecoveryStepVerification> StepResults { get; }
    public IReadOnlyList<RecoveryFinding> Findings { get; }
    public string Summary { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset CompletedUtc { get; }

    public static string ComputeFingerprint(
        Guid executionId,
        VerificationStatus status,
        Guid observedSnapshotId,
        IEnumerable<RecoveryStepVerification> stepResults,
        IEnumerable<RecoveryFinding> findings)
    {
        var sb = new StringBuilder();
        sb.Append("execution=").Append(executionId.ToString("D")).Append('\n');
        sb.Append("status=").Append(status).Append('\n');
        sb.Append("observed=").Append(observedSnapshotId.ToString("D")).Append('\n');
        foreach (RecoveryStepVerification step in stepResults
                     .OrderBy(s => s.Sequence)
                     .ThenBy(s => s.PlanStepFingerprint, StringComparer.Ordinal))
        {
            sb.Append("step=")
                .Append(step.Sequence).Append('|')
                .Append(step.PlanStepFingerprint).Append('|')
                .Append(step.Status).Append('|')
                .Append(step.ExpectedState ?? string.Empty).Append('|')
                .Append(step.ObservedState ?? string.Empty).Append('\n');
        }

        foreach (RecoveryFinding finding in findings
                     .OrderBy(f => f.Code, StringComparer.Ordinal)
                     .ThenBy(f => f.Identity ?? string.Empty, StringComparer.Ordinal)
                     .ThenBy(f => f.Message, StringComparer.Ordinal))
        {
            sb.Append("finding=")
                .Append(finding.Code).Append('|')
                .Append(finding.Severity).Append('|')
                .Append(finding.Identity ?? string.Empty).Append('|')
                .Append(finding.Message).Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(sb.ToString());
    }
}

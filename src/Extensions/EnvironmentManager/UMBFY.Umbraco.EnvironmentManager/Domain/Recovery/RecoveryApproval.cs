using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Recovery-plan approval, separate from original deployment approval.
/// Bound to an exact <see cref="RecoveryPlanFingerprint"/>.
/// </summary>
public sealed class RecoveryApproval
{
    public RecoveryApproval(
        Guid id,
        Guid recoveryPlanId,
        string recoveryPlanFingerprint,
        RecoveryApprovalStatus status,
        string requestedBy,
        DateTimeOffset requestedUtc,
        string? decidedBy = null,
        DateTimeOffset? decidedUtc = null,
        string? comment = null,
        bool destructiveAcknowledged = false,
        bool criticalAcknowledged = false,
        string? fingerprint = null)
    {
        Id = id;
        RecoveryPlanId = recoveryPlanId;
        RecoveryPlanFingerprint = Ensure.NotEmpty(recoveryPlanFingerprint, nameof(recoveryPlanFingerprint));
        Status = status;
        RequestedBy = Ensure.NotEmpty(requestedBy, nameof(requestedBy)).Trim();
        RequestedUtc = requestedUtc;
        DecidedBy = string.IsNullOrWhiteSpace(decidedBy) ? null : decidedBy.Trim();
        DecidedUtc = decidedUtc;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        DestructiveAcknowledged = destructiveAcknowledged;
        CriticalAcknowledged = criticalAcknowledged;
        Fingerprint = string.IsNullOrWhiteSpace(fingerprint)
            ? ComputeFingerprint(RecoveryPlanFingerprint, Status, RequestedBy, DestructiveAcknowledged, CriticalAcknowledged)
            : fingerprint.Trim();
    }

    public Guid Id { get; }
    public Guid RecoveryPlanId { get; }
    public string RecoveryPlanFingerprint { get; }
    public RecoveryApprovalStatus Status { get; }
    public string RequestedBy { get; }
    public DateTimeOffset RequestedUtc { get; }
    public string? DecidedBy { get; }
    public DateTimeOffset? DecidedUtc { get; }
    public string? Comment { get; }
    public bool DestructiveAcknowledged { get; }
    public bool CriticalAcknowledged { get; }
    public string Fingerprint { get; }

    public RecoveryApproval With(
        RecoveryApprovalStatus? status = null,
        string? decidedBy = null,
        DateTimeOffset? decidedUtc = null,
        string? comment = null,
        bool? destructiveAcknowledged = null,
        bool? criticalAcknowledged = null) =>
        new(
            Id,
            RecoveryPlanId,
            RecoveryPlanFingerprint,
            status ?? Status,
            RequestedBy,
            RequestedUtc,
            decidedBy ?? DecidedBy,
            decidedUtc ?? DecidedUtc,
            comment ?? Comment,
            destructiveAcknowledged ?? DestructiveAcknowledged,
            criticalAcknowledged ?? CriticalAcknowledged);

    public static string ComputeFingerprint(
        string recoveryPlanFingerprint,
        RecoveryApprovalStatus status,
        string requestedBy,
        bool destructiveAcknowledged,
        bool criticalAcknowledged)
    {
        var sb = new StringBuilder();
        sb.Append("planFp=").Append(recoveryPlanFingerprint).Append('\n');
        sb.Append("status=").Append(status).Append('\n');
        sb.Append("requestedBy=").Append(requestedBy).Append('\n');
        sb.Append("destructive=").Append(destructiveAcknowledged ? '1' : '0').Append('\n');
        sb.Append("critical=").Append(criticalAcknowledged ? '1' : '0').Append('\n');
        return SnapshotFingerprint.Sha256Hex(sb.ToString());
    }
}

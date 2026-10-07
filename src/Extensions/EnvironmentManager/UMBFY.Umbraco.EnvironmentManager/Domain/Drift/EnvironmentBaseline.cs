using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

/// <summary>Explicit expected-state baseline for one environment.</summary>
public sealed class EnvironmentBaseline
{
    public EnvironmentBaseline(
        Guid environmentId,
        Guid snapshotId,
        string fingerprint,
        DateTimeOffset establishedUtc,
        string? establishedBy = null,
        string? reason = null,
        string? remoteIdentityAtEstablishment = null,
        Guid? baselineLineageId = null)
    {
        if (environmentId == Guid.Empty)
        {
            throw new ArgumentException("Environment identity must be a non-empty GUID.", nameof(environmentId));
        }

        if (snapshotId == Guid.Empty)
        {
            throw new ArgumentException("Snapshot identity must be a non-empty GUID.", nameof(snapshotId));
        }

        EnvironmentId = environmentId;
        SnapshotId = snapshotId;
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        EstablishedUtc = establishedUtc;
        EstablishedBy = string.IsNullOrWhiteSpace(establishedBy) ? null : establishedBy.Trim();
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        RemoteIdentityAtEstablishment = string.IsNullOrWhiteSpace(remoteIdentityAtEstablishment)
            ? null
            : remoteIdentityAtEstablishment.Trim();
        BaselineLineageId = baselineLineageId ?? Guid.NewGuid();
    }

    public Guid EnvironmentId { get; }

    public Guid SnapshotId { get; }

    public string Fingerprint { get; }

    public DateTimeOffset EstablishedUtc { get; }

    public string? EstablishedBy { get; }

    public string? Reason { get; }

    /// <summary>Verified remote identity when the baseline was established (identity-safety gate).</summary>
    public string? RemoteIdentityAtEstablishment { get; }

    /// <summary>Stable lineage id for finding identity across checks under this baseline.</summary>
    public Guid BaselineLineageId { get; }
}

public sealed class BaselineHistoryEntry
{
    public BaselineHistoryEntry(
        Guid id,
        Guid environmentId,
        Guid snapshotId,
        string fingerprint,
        DateTimeOffset establishedUtc,
        string? establishedBy,
        string? reason,
        DateTimeOffset? supersededUtc,
        Guid baselineLineageId,
        string? remoteIdentityAtEstablishment = null)
    {
        Id = id;
        EnvironmentId = environmentId;
        SnapshotId = snapshotId;
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        EstablishedUtc = establishedUtc;
        EstablishedBy = establishedBy;
        Reason = reason;
        SupersededUtc = supersededUtc;
        BaselineLineageId = baselineLineageId;
        RemoteIdentityAtEstablishment = remoteIdentityAtEstablishment;
    }

    public Guid Id { get; }

    public Guid EnvironmentId { get; }

    public Guid SnapshotId { get; }

    public string Fingerprint { get; }

    public DateTimeOffset EstablishedUtc { get; }

    public string? EstablishedBy { get; }

    public string? Reason { get; }

    public DateTimeOffset? SupersededUtc { get; }

    public Guid BaselineLineageId { get; }

    public string? RemoteIdentityAtEstablishment { get; }

    public bool IsCurrent => SupersededUtc is null;
}

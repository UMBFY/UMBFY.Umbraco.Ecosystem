using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

public sealed class DriftCheck
{
    public DriftCheck(
        Guid id,
        Guid environmentId,
        Guid? baselineSnapshotId,
        Guid? currentSnapshotId,
        Guid? comparisonId,
        DriftStatus status,
        DateTimeOffset startedUtc,
        DateTimeOffset? completedUtc = null,
        int activeFindingCount = 0,
        int newFindingCount = 0,
        int resolvedFindingCount = 0,
        int acknowledgedFindingCount = 0,
        string? errorCode = null,
        string? errorMessage = null,
        string? actor = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Drift check identity must be a non-empty GUID.", nameof(id));
        }

        if (environmentId == Guid.Empty)
        {
            throw new ArgumentException("Environment identity must be a non-empty GUID.", nameof(environmentId));
        }

        Id = id;
        EnvironmentId = environmentId;
        BaselineSnapshotId = baselineSnapshotId;
        CurrentSnapshotId = currentSnapshotId;
        ComparisonId = comparisonId;
        Status = status;
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
        ActiveFindingCount = activeFindingCount;
        NewFindingCount = newFindingCount;
        ResolvedFindingCount = resolvedFindingCount;
        AcknowledgedFindingCount = acknowledgedFindingCount;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        ErrorMessage = string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage.Trim();
        Actor = string.IsNullOrWhiteSpace(actor) ? null : actor.Trim();
    }

    public Guid Id { get; }

    public Guid EnvironmentId { get; }

    public Guid? BaselineSnapshotId { get; }

    public Guid? CurrentSnapshotId { get; }

    public Guid? ComparisonId { get; }

    public DriftStatus Status { get; }

    public DateTimeOffset StartedUtc { get; }

    public DateTimeOffset? CompletedUtc { get; }

    public int ActiveFindingCount { get; }

    public int NewFindingCount { get; }

    public int ResolvedFindingCount { get; }

    public int AcknowledgedFindingCount { get; }

    public string? ErrorCode { get; }

    public string? ErrorMessage { get; }

    public string? Actor { get; }

    public bool IsSuccessful => Status is DriftStatus.Clean or DriftStatus.Drifted or DriftStatus.Conflict or DriftStatus.Unknown
                                && string.IsNullOrWhiteSpace(ErrorCode);
}

public sealed class DriftEvent
{
    public DriftEvent(
        Guid id,
        Guid environmentId,
        DriftEventKind kind,
        DateTimeOffset occurredUtc,
        Guid? findingId = null,
        Guid? checkId = null,
        string? actor = null,
        string? detail = null)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        EnvironmentId = environmentId;
        Kind = kind;
        OccurredUtc = occurredUtc;
        FindingId = findingId;
        CheckId = checkId;
        Actor = string.IsNullOrWhiteSpace(actor) ? null : actor.Trim();
        Detail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
        _ = Ensure.NotEmpty(EnvironmentId.ToString("D"), nameof(environmentId));
    }

    public Guid Id { get; }

    public Guid EnvironmentId { get; }

    public DriftEventKind Kind { get; }

    public DateTimeOffset OccurredUtc { get; }

    public Guid? FindingId { get; }

    public Guid? CheckId { get; }

    public string? Actor { get; }

    public string? Detail { get; }
}

public sealed class DriftSummary
{
    public DriftSummary(
        DriftStatus status,
        int active,
        int acknowledged,
        int resolved,
        int info,
        int low,
        int medium,
        int high,
        int critical,
        DateTimeOffset? lastCheckedUtc,
        Guid? baselineSnapshotId,
        DateTimeOffset? baselineEstablishedUtc)
    {
        Status = status;
        Active = active;
        Acknowledged = acknowledged;
        Resolved = resolved;
        Info = info;
        Low = low;
        Medium = medium;
        High = high;
        Critical = critical;
        LastCheckedUtc = lastCheckedUtc;
        BaselineSnapshotId = baselineSnapshotId;
        BaselineEstablishedUtc = baselineEstablishedUtc;
    }

    public DriftStatus Status { get; }

    public int Active { get; }

    public int Acknowledged { get; }

    public int Resolved { get; }

    public int Info { get; }

    public int Low { get; }

    public int Medium { get; }

    public int High { get; }

    public int Critical { get; }

    public DateTimeOffset? LastCheckedUtc { get; }

    public Guid? BaselineSnapshotId { get; }

    public DateTimeOffset? BaselineEstablishedUtc { get; }

    public static DriftSummary Empty => new(DriftStatus.Unknown, 0, 0, 0, 0, 0, 0, 0, 0, null, null, null);
}

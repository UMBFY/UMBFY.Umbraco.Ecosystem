using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class SetBaselineRequestModel
{
    public Guid SnapshotId { get; set; }

    public string? Reason { get; set; }
}

public sealed class AcknowledgeDriftRequestModel
{
    public string? Note { get; set; }
}

public sealed class DriftCheckRequestModel
{
    public Guid? CurrentSnapshotId { get; set; }

    public bool CaptureFreshSnapshot { get; set; } = true;
}

public sealed class BaselineResponseModel
{
    public required Guid EnvironmentId { get; init; }

    public required Guid SnapshotId { get; init; }

    public required string Fingerprint { get; init; }

    public required DateTimeOffset EstablishedUtc { get; init; }

    public string? EstablishedBy { get; init; }

    public string? Reason { get; init; }

    public required Guid BaselineLineageId { get; init; }
}

public sealed class BaselineHistoryResponseModel
{
    public required BaselineHistoryItemResponseModel[] Items { get; init; }
}

public sealed class BaselineHistoryItemResponseModel
{
    public required Guid Id { get; init; }

    public required Guid SnapshotId { get; init; }

    public required string Fingerprint { get; init; }

    public required DateTimeOffset EstablishedUtc { get; init; }

    public string? EstablishedBy { get; init; }

    public string? Reason { get; init; }

    public DateTimeOffset? SupersededUtc { get; init; }

    public required Guid BaselineLineageId { get; init; }

    public required bool IsCurrent { get; init; }
}

public sealed class DriftSummaryResponseModel
{
    public required string Status { get; init; }

    public required int Active { get; init; }

    public required int Acknowledged { get; init; }

    public required int Resolved { get; init; }

    public required int Info { get; init; }

    public required int Low { get; init; }

    public required int Medium { get; init; }

    public required int High { get; init; }

    public required int Critical { get; init; }

    public DateTimeOffset? LastCheckedUtc { get; init; }

    public Guid? BaselineSnapshotId { get; init; }

    public DateTimeOffset? BaselineEstablishedUtc { get; init; }
}

public sealed class DriftCheckResponseModel
{
    public required Guid Id { get; init; }

    public required Guid EnvironmentId { get; init; }

    public Guid? BaselineSnapshotId { get; init; }

    public Guid? CurrentSnapshotId { get; init; }

    public Guid? ComparisonId { get; init; }

    public required string Status { get; init; }

    public required DateTimeOffset StartedUtc { get; init; }

    public DateTimeOffset? CompletedUtc { get; init; }

    public required int ActiveFindingCount { get; init; }

    public required int NewFindingCount { get; init; }

    public required int ResolvedFindingCount { get; init; }

    public required int AcknowledgedFindingCount { get; init; }

    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }
}

public sealed class DriftFindingResponseModel
{
    public required Guid Id { get; init; }

    public required Guid EnvironmentId { get; init; }

    public required string Signature { get; init; }

    public required string Kind { get; init; }

    public required string DifferenceState { get; init; }

    public required string Severity { get; init; }

    public required string Status { get; init; }

    public required DateTimeOffset FirstDetectedUtc { get; init; }

    public required DateTimeOffset LastDetectedUtc { get; init; }

    public DateTimeOffset? ResolvedUtc { get; init; }

    public required Guid BaselineSnapshotId { get; init; }

    public required Guid CurrentSnapshotId { get; init; }

    public string? LogicalIdentity { get; init; }

    public string? StableKey { get; init; }

    public required string Name { get; init; }

    public string? ExpectedFingerprint { get; init; }

    public string? CurrentFingerprint { get; init; }

    public required FieldDifferenceResponseModel[] FieldDifferences { get; init; }

    public string? Reason { get; init; }

    public string? AcknowledgedBy { get; init; }

    public DateTimeOffset? AcknowledgedUtc { get; init; }

    public string? AcknowledgementNote { get; init; }

    public Guid? PreviousFindingId { get; init; }

    public required int Occurrence { get; init; }
}

public sealed class DriftFindingsListResponseModel
{
    public required DriftFindingResponseModel[] Items { get; init; }

    public required int Total { get; init; }
}

public sealed class DriftChecksListResponseModel
{
    public required DriftCheckResponseModel[] Items { get; init; }
}

public sealed class DriftEventsListResponseModel
{
    public required DriftEventResponseModel[] Items { get; init; }
}

public sealed class DriftEventResponseModel
{
    public required Guid Id { get; init; }

    public required string Kind { get; init; }

    public required DateTimeOffset OccurredUtc { get; init; }

    public Guid? FindingId { get; init; }

    public Guid? CheckId { get; init; }

    public string? Actor { get; init; }

    public string? Detail { get; init; }
}

public static class DriftMapper
{
    public static BaselineResponseModel MapBaseline(EnvironmentBaseline baseline) =>
        new()
        {
            EnvironmentId = baseline.EnvironmentId,
            SnapshotId = baseline.SnapshotId,
            Fingerprint = baseline.Fingerprint,
            EstablishedUtc = baseline.EstablishedUtc,
            EstablishedBy = baseline.EstablishedBy,
            Reason = baseline.Reason,
            BaselineLineageId = baseline.BaselineLineageId,
        };

    public static BaselineHistoryItemResponseModel MapHistory(BaselineHistoryEntry entry) =>
        new()
        {
            Id = entry.Id,
            SnapshotId = entry.SnapshotId,
            Fingerprint = entry.Fingerprint,
            EstablishedUtc = entry.EstablishedUtc,
            EstablishedBy = entry.EstablishedBy,
            Reason = entry.Reason,
            SupersededUtc = entry.SupersededUtc,
            BaselineLineageId = entry.BaselineLineageId,
            IsCurrent = entry.IsCurrent,
        };

    public static DriftSummaryResponseModel MapSummary(DriftSummary summary) =>
        new()
        {
            Status = summary.Status.ToString(),
            Active = summary.Active,
            Acknowledged = summary.Acknowledged,
            Resolved = summary.Resolved,
            Info = summary.Info,
            Low = summary.Low,
            Medium = summary.Medium,
            High = summary.High,
            Critical = summary.Critical,
            LastCheckedUtc = summary.LastCheckedUtc,
            BaselineSnapshotId = summary.BaselineSnapshotId,
            BaselineEstablishedUtc = summary.BaselineEstablishedUtc,
        };

    public static DriftCheckResponseModel MapCheck(DriftCheck check) =>
        new()
        {
            Id = check.Id,
            EnvironmentId = check.EnvironmentId,
            BaselineSnapshotId = check.BaselineSnapshotId,
            CurrentSnapshotId = check.CurrentSnapshotId,
            ComparisonId = check.ComparisonId,
            Status = check.Status.ToString(),
            StartedUtc = check.StartedUtc,
            CompletedUtc = check.CompletedUtc,
            ActiveFindingCount = check.ActiveFindingCount,
            NewFindingCount = check.NewFindingCount,
            ResolvedFindingCount = check.ResolvedFindingCount,
            AcknowledgedFindingCount = check.AcknowledgedFindingCount,
            ErrorCode = check.ErrorCode,
            ErrorMessage = check.ErrorMessage,
        };

    public static DriftFindingResponseModel MapFinding(DriftFinding finding) =>
        new()
        {
            Id = finding.Id,
            EnvironmentId = finding.EnvironmentId,
            Signature = finding.Signature,
            Kind = finding.Kind.ToString(),
            DifferenceState = finding.DifferenceState.ToString(),
            Severity = finding.Severity.ToString(),
            Status = finding.Status.ToString(),
            FirstDetectedUtc = finding.FirstDetectedUtc,
            LastDetectedUtc = finding.LastDetectedUtc,
            ResolvedUtc = finding.ResolvedUtc,
            BaselineSnapshotId = finding.BaselineSnapshotId,
            CurrentSnapshotId = finding.CurrentSnapshotId,
            LogicalIdentity = finding.LogicalIdentity,
            StableKey = finding.StableKey,
            Name = finding.Name,
            ExpectedFingerprint = finding.ExpectedFingerprint,
            CurrentFingerprint = finding.CurrentFingerprint,
            FieldDifferences = finding.FieldDifferences.Select(f => new FieldDifferenceResponseModel
            {
                Path = f.Path,
                ChangeType = f.ChangeType.ToString(),
                SourceValue = f.SourceValue,
                TargetValue = f.TargetValue,
            }).ToArray(),
            Reason = finding.Reason,
            AcknowledgedBy = finding.AcknowledgedBy,
            AcknowledgedUtc = finding.AcknowledgedUtc,
            AcknowledgementNote = finding.AcknowledgementNote,
            PreviousFindingId = finding.PreviousFindingId,
            Occurrence = finding.Occurrence,
        };

    public static DriftEventResponseModel MapEvent(DriftEvent evt) =>
        new()
        {
            Id = evt.Id,
            Kind = evt.Kind.ToString(),
            OccurredUtc = evt.OccurredUtc,
            FindingId = evt.FindingId,
            CheckId = evt.CheckId,
            Actor = evt.Actor,
            Detail = evt.Detail,
        };
}

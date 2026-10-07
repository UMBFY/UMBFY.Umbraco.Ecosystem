using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class ComparisonCreateRequestModel
{
    public Guid SourceEnvironmentId { get; set; }

    public Guid TargetEnvironmentId { get; set; }

    public Guid? SourceSnapshotId { get; set; }

    public Guid? TargetSnapshotId { get; set; }

    public bool UseLatestSuccessfulSnapshots { get; set; } = true;
}

public sealed class ComparisonSummaryResponseModel
{
    public required Guid Id { get; init; }

    public required Guid SourceEnvironmentId { get; init; }

    public required Guid TargetEnvironmentId { get; init; }

    public required Guid SourceSnapshotId { get; init; }

    public required Guid TargetSnapshotId { get; init; }

    public required DateTimeOffset CreatedUtc { get; init; }

    public required string ComparisonSchemaVersion { get; init; }

    public required string ComparisonFingerprint { get; init; }

    public required DateTimeOffset SourceSnapshotCapturedUtc { get; init; }

    public required DateTimeOffset TargetSnapshotCapturedUtc { get; init; }

    public required string SourceSnapshotFingerprint { get; init; }

    public required string TargetSnapshotFingerprint { get; init; }

    public required int Total { get; init; }

    public required int Unchanged { get; init; }

    public required int Added { get; init; }

    public required int Modified { get; init; }

    public required int Removed { get; init; }

    public required int Conflict { get; init; }

    public required int Unknown { get; init; }

    public required Dictionary<string, ComparisonKindSummaryResponseModel> ByKind { get; init; }
}

public sealed class ComparisonKindSummaryResponseModel
{
    public required int Total { get; init; }

    public required int Unchanged { get; init; }

    public required int Added { get; init; }

    public required int Modified { get; init; }

    public required int Removed { get; init; }

    public required int Conflict { get; init; }

    public required int Unknown { get; init; }
}

public sealed class ComparisonListResponseModel
{
    public required ComparisonSummaryResponseModel[] Items { get; init; }

    public required int Total { get; init; }
}

public sealed class ComparisonDetailResponseModel
{
    public required ComparisonSummaryResponseModel Comparison { get; init; }

    public required ComparisonDifferenceResponseModel[] Differences { get; init; }

    public required int TotalFiltered { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }
}

public sealed class ComparisonDifferenceResponseModel
{
    public required string Kind { get; init; }

    public required string State { get; init; }

    public required string MatchConfidence { get; init; }

    public required string StableKey { get; init; }

    public required string Name { get; init; }

    public string? SourceIdentity { get; init; }

    public string? TargetIdentity { get; init; }

    public string? LogicalIdentity { get; init; }

    public string? SourceFingerprint { get; init; }

    public string? TargetFingerprint { get; init; }

    public string? Summary { get; init; }

    public string? UnknownReasonCode { get; init; }

    public required FieldDifferenceResponseModel[] FieldDifferences { get; init; }

    public DifferenceConflictResponseModel? Conflict { get; init; }
}

public sealed class FieldDifferenceResponseModel
{
    public required string Path { get; init; }

    public required string ChangeType { get; init; }

    public string? SourceValue { get; init; }

    public string? TargetValue { get; init; }
}

public sealed class DifferenceConflictResponseModel
{
    public required string Code { get; init; }

    public required string Message { get; init; }

    public required string[] CandidateIdentities { get; init; }
}

public static class ComparisonMapper
{
    public static ComparisonSummaryResponseModel MapSummary(EnvironmentComparison comparison) =>
        new()
        {
            Id = comparison.Id,
            SourceEnvironmentId = comparison.SourceEnvironmentId,
            TargetEnvironmentId = comparison.TargetEnvironmentId,
            SourceSnapshotId = comparison.SourceSnapshotId,
            TargetSnapshotId = comparison.TargetSnapshotId,
            CreatedUtc = comparison.CreatedUtc,
            ComparisonSchemaVersion = comparison.ComparisonSchemaVersion,
            ComparisonFingerprint = comparison.ComparisonFingerprint,
            SourceSnapshotCapturedUtc = comparison.SourceSnapshotCapturedUtc,
            TargetSnapshotCapturedUtc = comparison.TargetSnapshotCapturedUtc,
            SourceSnapshotFingerprint = comparison.SourceSnapshotFingerprint,
            TargetSnapshotFingerprint = comparison.TargetSnapshotFingerprint,
            Total = comparison.Summary.Total,
            Unchanged = comparison.Summary.Unchanged,
            Added = comparison.Summary.Added,
            Modified = comparison.Summary.Modified,
            Removed = comparison.Summary.Removed,
            Conflict = comparison.Summary.Conflict,
            Unknown = comparison.Summary.Unknown,
            ByKind = comparison.Summary.ByKind.ToDictionary(
                k => k.Key,
                v => new ComparisonKindSummaryResponseModel
                {
                    Total = v.Value.Total,
                    Unchanged = v.Value.Unchanged,
                    Added = v.Value.Added,
                    Modified = v.Value.Modified,
                    Removed = v.Value.Removed,
                    Conflict = v.Value.Conflict,
                    Unknown = v.Value.Unknown,
                },
                StringComparer.Ordinal),
        };

    public static ComparisonSummaryResponseModel MapListEntry(ComparisonListEntry entry) =>
        new()
        {
            Id = entry.Id,
            SourceEnvironmentId = entry.SourceEnvironmentId,
            TargetEnvironmentId = entry.TargetEnvironmentId,
            SourceSnapshotId = entry.SourceSnapshotId,
            TargetSnapshotId = entry.TargetSnapshotId,
            CreatedUtc = entry.CreatedUtc,
            ComparisonSchemaVersion = entry.ComparisonSchemaVersion,
            ComparisonFingerprint = entry.ComparisonFingerprint,
            SourceSnapshotCapturedUtc = entry.CreatedUtc,
            TargetSnapshotCapturedUtc = entry.CreatedUtc,
            SourceSnapshotFingerprint = string.Empty,
            TargetSnapshotFingerprint = string.Empty,
            Total = entry.Total,
            Unchanged = entry.Unchanged,
            Added = entry.Added,
            Modified = entry.Modified,
            Removed = entry.Removed,
            Conflict = entry.Conflict,
            Unknown = entry.Unknown,
            ByKind = new Dictionary<string, ComparisonKindSummaryResponseModel>(StringComparer.Ordinal),
        };

    public static ComparisonDifferenceResponseModel MapDifference(EnvironmentDifference difference) =>
        new()
        {
            Kind = difference.Kind.ToString(),
            State = difference.State.ToString(),
            MatchConfidence = difference.MatchConfidence.ToString(),
            StableKey = difference.StableKey,
            Name = difference.Name,
            SourceIdentity = difference.SourceIdentity,
            TargetIdentity = difference.TargetIdentity,
            LogicalIdentity = difference.LogicalIdentity,
            SourceFingerprint = difference.SourceFingerprint,
            TargetFingerprint = difference.TargetFingerprint,
            Summary = difference.Summary,
            UnknownReasonCode = difference.UnknownReasonCode,
            FieldDifferences = difference.FieldDifferences.Select(f => new FieldDifferenceResponseModel
            {
                Path = f.Path,
                ChangeType = f.ChangeType.ToString(),
                SourceValue = f.SourceValue,
                TargetValue = f.TargetValue,
            }).ToArray(),
            Conflict = difference.Conflict is null
                ? null
                : new DifferenceConflictResponseModel
                {
                    Code = difference.Conflict.Code,
                    Message = difference.Conflict.Message,
                    CandidateIdentities = difference.Conflict.CandidateIdentities.ToArray(),
                },
        };
}

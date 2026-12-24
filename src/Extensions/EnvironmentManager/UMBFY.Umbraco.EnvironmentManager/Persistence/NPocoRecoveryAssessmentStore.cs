using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoRecoveryAssessmentStore : IRecoveryAssessmentStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoRecoveryAssessmentStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<RecoveryAssessment> SaveAsync(RecoveryAssessment assessment, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(assessment, nameof(assessment));

        using IScope scope = _scopeProvider.CreateWriteScope();
        RecoveryAssessmentDto? existing = scope.Database.SingleOrDefault<RecoveryAssessmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryAssessmentsTableName} WHERE id = @0",
            assessment.Id);
        if (existing is not null)
        {
            throw new InvalidOperationException($"Recovery assessment '{assessment.Id:D}' is immutable.");
        }

        scope.Database.Insert(ToDto(assessment));
        scope.Complete();
        return Task.FromResult(assessment);
    }

    public Task<RecoveryAssessment?> GetByIdAsync(Guid assessmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        RecoveryAssessmentDto? dto = scope.Database.SingleOrDefault<RecoveryAssessmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryAssessmentsTableName} WHERE id = @0",
            assessmentId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<RecoveryAssessment>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<RecoveryAssessmentDto> rows = scope.Database.SkipTake<RecoveryAssessmentDto>(
            skip,
            take,
            $"""
             SELECT * FROM {EnvironmentManagerConstants.RecoveryAssessmentsTableName}
             WHERE deploymentId = @0
             ORDER BY startedUtc DESC
             """,
            deploymentId);
        return Task.FromResult<IReadOnlyList<RecoveryAssessment>>(
            rows.Select(FromDto).ToArray());
    }

    private static RecoveryAssessmentDto ToDto(RecoveryAssessment a) =>
        new()
        {
            Id = a.Id,
            DeploymentId = a.DeploymentId,
            PlanId = a.PlanId,
            Status = (int)a.Status,
            Mode = (int)a.Mode,
            Actor = a.Actor,
            StartedUtc = a.StartedUtc.UtcDateTime,
            CompletedUtc = a.CompletedUtc.UtcDateTime,
            SchemaVersion = a.SchemaVersion,
            PolicyVersion = a.PolicyVersion,
            Fingerprint = a.Fingerprint,
            PayloadJson = JsonSerializer.Serialize(ToPayload(a), JsonOptions),
        };

    private static RecoveryAssessment FromDto(RecoveryAssessmentDto dto)
    {
        AssessmentPayload payload = JsonSerializer.Deserialize<AssessmentPayload>(dto.PayloadJson, JsonOptions)
            ?? throw new InvalidOperationException($"Recovery assessment '{dto.Id:D}' payload is corrupt.");

        return new RecoveryAssessment(
            dto.Id,
            dto.DeploymentId,
            payload.DeploymentFingerprint,
            dto.PlanId,
            payload.PlanFingerprint,
            payload.SourceEnvironmentId,
            payload.TargetEnvironmentId,
            payload.TargetRemoteIdentity,
            payload.BaselineSnapshotId,
            payload.BaselineSnapshotFingerprint,
            payload.ObservedSnapshotId,
            payload.ObservedSnapshotFingerprint,
            dto.SchemaVersion,
            dto.PolicyVersion,
            (RecoveryAssessmentStatus)dto.Status,
            (RecoveryMode)dto.Mode,
            dto.Actor,
            new DateTimeOffset(DateTime.SpecifyKind(dto.StartedUtc, DateTimeKind.Utc)),
            new DateTimeOffset(DateTime.SpecifyKind(dto.CompletedUtc, DateTimeKind.Utc)),
            MapChanges(payload.AppliedChanges),
            MapChanges(payload.UnappliedChanges),
            MapChanges(payload.SubsequentChanges),
            MapChanges(payload.Conflicts),
            MapFindings(payload.Findings),
            MapRecommended(payload.RecommendedOperations),
            new RecoveryAssessmentSummary(
                payload.Summary.AppliedCount,
                payload.Summary.UnappliedCount,
                payload.Summary.SubsequentCount,
                payload.Summary.ConflictCount,
                payload.Summary.BlockingCount,
                payload.Summary.WarningCount,
                payload.Summary.RecommendedStepCount),
            dto.Fingerprint,
            payload.FailureMessage);
    }

    private static AssessmentPayload ToPayload(RecoveryAssessment a) =>
        new()
        {
            DeploymentFingerprint = a.DeploymentFingerprint,
            PlanFingerprint = a.PlanFingerprint,
            SourceEnvironmentId = a.SourceEnvironmentId,
            TargetEnvironmentId = a.TargetEnvironmentId,
            TargetRemoteIdentity = a.TargetRemoteIdentity,
            BaselineSnapshotId = a.BaselineSnapshotId,
            BaselineSnapshotFingerprint = a.BaselineSnapshotFingerprint,
            ObservedSnapshotId = a.ObservedSnapshotId,
            ObservedSnapshotFingerprint = a.ObservedSnapshotFingerprint,
            FailureMessage = a.FailureMessage,
            AppliedChanges = a.AppliedChanges.Select(ToChange).ToArray(),
            UnappliedChanges = a.UnappliedChanges.Select(ToChange).ToArray(),
            SubsequentChanges = a.SubsequentChanges.Select(ToChange).ToArray(),
            Conflicts = a.Conflicts.Select(ToChange).ToArray(),
            Findings = a.Findings.Select(ToFinding).ToArray(),
            RecommendedOperations = a.RecommendedOperations.Select(ToRecommended).ToArray(),
            Summary = new SummaryPayload
            {
                AppliedCount = a.Summary.AppliedCount,
                UnappliedCount = a.Summary.UnappliedCount,
                SubsequentCount = a.Summary.SubsequentCount,
                ConflictCount = a.Summary.ConflictCount,
                BlockingCount = a.Summary.BlockingCount,
                WarningCount = a.Summary.WarningCount,
                RecommendedStepCount = a.Summary.RecommendedStepCount,
            },
        };

    private static ChangePayload ToChange(RecoveryChange c) =>
        new()
        {
            Kind = c.Kind,
            Identity = c.Identity,
            DisplayName = c.DisplayName,
            OriginalOperation = c.OriginalOperation,
            Classification = c.Classification,
            BaselineFingerprint = c.BaselineFingerprint,
            ExpectedFingerprint = c.ExpectedFingerprint,
            ObservedFingerprint = c.ObservedFingerprint,
            FieldPaths = c.FieldPaths.ToArray(),
            Evidence = c.Evidence.ToArray(),
        };

    private static FindingPayload ToFinding(RecoveryFinding f) =>
        new()
        {
            Code = f.Code,
            Severity = f.Severity,
            Kind = f.Kind,
            Identity = f.Identity,
            Expected = f.Expected,
            Observed = f.Observed,
            FieldPath = f.FieldPath,
            Message = f.Message,
            Evidence = f.Evidence.ToArray(),
        };

    private static RecommendedPayload ToRecommended(RecoveryRecommendedOperation o) =>
        new()
        {
            Operation = o.Operation,
            Kind = o.Kind,
            Identity = o.Identity,
            DisplayName = o.DisplayName,
            StableKey = o.StableKey,
            CanonicalData = o.CanonicalData,
            ExpectedFingerprint = o.ExpectedFingerprint,
            BaselineFingerprint = o.BaselineFingerprint,
            ObservedFingerprint = o.ObservedFingerprint,
            DependencyStableKeys = o.DependencyStableKeys.ToArray(),
            BlockedReason = o.BlockedReason,
        };

    private static IReadOnlyList<RecoveryChange> MapChanges(ChangePayload[]? items) =>
        (items ?? Array.Empty<ChangePayload>())
            .Select(c => new RecoveryChange(
                c.Kind,
                c.Identity,
                c.DisplayName,
                c.OriginalOperation,
                c.Classification,
                c.BaselineFingerprint,
                c.ExpectedFingerprint,
                c.ObservedFingerprint,
                c.FieldPaths,
                c.Evidence))
            .ToArray();

    private static IReadOnlyList<RecoveryFinding> MapFindings(FindingPayload[]? items) =>
        (items ?? Array.Empty<FindingPayload>())
            .Select(f => new RecoveryFinding(
                f.Code,
                f.Severity,
                f.Kind,
                f.Identity,
                f.Expected,
                f.Observed,
                f.FieldPath,
                f.Message,
                f.Evidence))
            .ToArray();

    private static IReadOnlyList<RecoveryRecommendedOperation> MapRecommended(RecommendedPayload[]? items) =>
        (items ?? Array.Empty<RecommendedPayload>())
            .Select(o => new RecoveryRecommendedOperation(
                o.Operation,
                o.Kind,
                o.Identity,
                o.DisplayName,
                o.StableKey,
                o.CanonicalData,
                o.ExpectedFingerprint,
                o.BaselineFingerprint,
                o.ObservedFingerprint,
                o.DependencyStableKeys,
                o.BlockedReason))
            .ToArray();

    private sealed class AssessmentPayload
    {
        public string DeploymentFingerprint { get; set; } = string.Empty;
        public string PlanFingerprint { get; set; } = string.Empty;
        public Guid SourceEnvironmentId { get; set; }
        public Guid TargetEnvironmentId { get; set; }
        public string? TargetRemoteIdentity { get; set; }
        public Guid? BaselineSnapshotId { get; set; }
        public string? BaselineSnapshotFingerprint { get; set; }
        public Guid? ObservedSnapshotId { get; set; }
        public string? ObservedSnapshotFingerprint { get; set; }
        public string? FailureMessage { get; set; }
        public ChangePayload[] AppliedChanges { get; set; } = Array.Empty<ChangePayload>();
        public ChangePayload[] UnappliedChanges { get; set; } = Array.Empty<ChangePayload>();
        public ChangePayload[] SubsequentChanges { get; set; } = Array.Empty<ChangePayload>();
        public ChangePayload[] Conflicts { get; set; } = Array.Empty<ChangePayload>();
        public FindingPayload[] Findings { get; set; } = Array.Empty<FindingPayload>();
        public RecommendedPayload[] RecommendedOperations { get; set; } = Array.Empty<RecommendedPayload>();
        public SummaryPayload Summary { get; set; } = new();
    }

    private sealed class ChangePayload
    {
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public PlanOperation OriginalOperation { get; set; }
        public RecoveryChangeClassification Classification { get; set; }
        public string? BaselineFingerprint { get; set; }
        public string? ExpectedFingerprint { get; set; }
        public string? ObservedFingerprint { get; set; }
        public string[] FieldPaths { get; set; } = Array.Empty<string>();
        public string[] Evidence { get; set; } = Array.Empty<string>();
    }

    private sealed class FindingPayload
    {
        public string Code { get; set; } = string.Empty;
        public RecoveryFindingSeverity Severity { get; set; }
        public SnapshotItemKind? Kind { get; set; }
        public string? Identity { get; set; }
        public string? Expected { get; set; }
        public string? Observed { get; set; }
        public string? FieldPath { get; set; }
        public string Message { get; set; } = string.Empty;
        public string[] Evidence { get; set; } = Array.Empty<string>();
    }

    private sealed class RecommendedPayload
    {
        public RecoveryOperation Operation { get; set; }
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string StableKey { get; set; } = string.Empty;
        public string? CanonicalData { get; set; }
        public string? ExpectedFingerprint { get; set; }
        public string? BaselineFingerprint { get; set; }
        public string? ObservedFingerprint { get; set; }
        public string[] DependencyStableKeys { get; set; } = Array.Empty<string>();
        public string? BlockedReason { get; set; }
    }

    private sealed class SummaryPayload
    {
        public int AppliedCount { get; set; }
        public int UnappliedCount { get; set; }
        public int SubsequentCount { get; set; }
        public int ConflictCount { get; set; }
        public int BlockingCount { get; set; }
        public int WarningCount { get; set; }
        public int RecommendedStepCount { get; set; }
    }
}

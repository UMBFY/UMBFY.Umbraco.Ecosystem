using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoRecoveryPlanStore : IRecoveryPlanStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoRecoveryPlanStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<RecoveryPlan> SaveAsync(RecoveryPlan plan, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(plan, nameof(plan));

        using IScope scope = _scopeProvider.CreateWriteScope();
        RecoveryPlanDto? existing = scope.Database.SingleOrDefault<RecoveryPlanDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryPlansTableName} WHERE id = @0",
            plan.Id);
        if (existing is not null)
        {
            throw new InvalidOperationException($"Recovery plan '{plan.Id:D}' is immutable.");
        }

        scope.Database.Insert(ToDto(plan));
        scope.Complete();
        return Task.FromResult(plan);
    }

    public Task<RecoveryPlan?> GetByIdAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        RecoveryPlanDto? dto = scope.Database.SingleOrDefault<RecoveryPlanDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryPlansTableName} WHERE id = @0",
            planId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<RecoveryPlan>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<RecoveryPlanDto> rows = scope.Database.SkipTake<RecoveryPlanDto>(
            skip,
            take,
            $"""
             SELECT * FROM {EnvironmentManagerConstants.RecoveryPlansTableName}
             WHERE deploymentId = @0
             ORDER BY createdUtc DESC
             """,
            deploymentId);
        return Task.FromResult<IReadOnlyList<RecoveryPlan>>(
            rows.Select(FromDto).ToArray());
    }

    private static RecoveryPlanDto ToDto(RecoveryPlan plan) =>
        new()
        {
            Id = plan.Id,
            AssessmentId = plan.AssessmentId,
            DeploymentId = plan.DeploymentId,
            TargetEnvironmentId = plan.TargetEnvironmentId,
            Status = (int)plan.Status,
            Mode = (int)plan.Mode,
            CreatedBy = plan.CreatedBy,
            CreatedUtc = plan.CreatedUtc.UtcDateTime,
            SchemaVersion = plan.SchemaVersion,
            PolicyVersion = plan.PolicyVersion,
            Fingerprint = plan.Fingerprint,
            Destructive = plan.Destructive,
            PayloadJson = JsonSerializer.Serialize(ToPayload(plan), JsonOptions),
        };

    private static RecoveryPlan FromDto(RecoveryPlanDto dto)
    {
        PlanPayload payload = JsonSerializer.Deserialize<PlanPayload>(dto.PayloadJson, JsonOptions)
            ?? throw new InvalidOperationException($"Recovery plan '{dto.Id:D}' payload is corrupt.");

        return new RecoveryPlan(
            dto.Id,
            dto.AssessmentId,
            dto.DeploymentId,
            payload.DeploymentFingerprint,
            payload.OriginalPlanId,
            payload.OriginalPlanFingerprint,
            dto.TargetEnvironmentId,
            payload.TargetRemoteIdentity,
            payload.BaselineSnapshotId,
            payload.ObservedSnapshotId,
            dto.SchemaVersion,
            dto.PolicyVersion,
            (RecoveryPlanStatus)dto.Status,
            (RecoveryMode)dto.Mode,
            dto.CreatedBy,
            new DateTimeOffset(DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc)),
            (payload.Steps ?? Array.Empty<StepPayload>()).Select(s => new RecoveryPlanStep(
                s.Id,
                s.Sequence,
                s.Operation,
                s.Kind,
                s.Identity,
                s.DisplayName,
                s.StableKey,
                s.CanonicalData,
                s.ExpectedFingerprint,
                s.BaselineFingerprint,
                s.ObservedFingerprintAtPlan,
                (s.Preconditions ?? Array.Empty<ConditionPayload>())
                    .Select(c => new StepCondition(c.Code, c.Message, c.Evidence)).ToArray(),
                (s.Postconditions ?? Array.Empty<ConditionPayload>())
                    .Select(c => new StepCondition(c.Code, c.Message, c.Evidence)).ToArray(),
                s.DependencyStableKeys ?? Array.Empty<string>(),
                s.Fingerprint,
                s.BlockedReason)).ToArray(),
            (payload.Findings ?? Array.Empty<FindingPayload>()).Select(f => new RecoveryFinding(
                f.Code,
                f.Severity,
                f.Kind,
                f.Identity,
                f.Expected,
                f.Observed,
                f.FieldPath,
                f.Message,
                f.Evidence)).ToArray(),
            payload.RiskLevel,
            dto.Destructive,
            dto.Fingerprint,
            payload.ExpectedStateDescriptor,
            payload.ApprovalRequestId);
    }

    private static PlanPayload ToPayload(RecoveryPlan plan) =>
        new()
        {
            DeploymentFingerprint = plan.DeploymentFingerprint,
            OriginalPlanId = plan.PlanId,
            OriginalPlanFingerprint = plan.PlanFingerprint,
            TargetRemoteIdentity = plan.TargetRemoteIdentity,
            BaselineSnapshotId = plan.BaselineSnapshotId,
            ObservedSnapshotId = plan.ObservedSnapshotId,
            ExpectedStateDescriptor = plan.ExpectedStateDescriptor,
            ApprovalRequestId = plan.ApprovalRequestId,
            RiskLevel = plan.RiskLevel,
            Steps = plan.Steps.Select(s => new StepPayload
            {
                Id = s.Id,
                Sequence = s.Sequence,
                Operation = s.Operation,
                Kind = s.Kind,
                Identity = s.Identity,
                DisplayName = s.DisplayName,
                StableKey = s.StableKey,
                CanonicalData = s.CanonicalData,
                ExpectedFingerprint = s.ExpectedFingerprint,
                BaselineFingerprint = s.BaselineFingerprint,
                ObservedFingerprintAtPlan = s.ObservedFingerprintAtPlan,
                Preconditions = s.Preconditions.Select(c => new ConditionPayload(c.Code, c.Message, c.Evidence)).ToArray(),
                Postconditions = s.Postconditions.Select(c => new ConditionPayload(c.Code, c.Message, c.Evidence)).ToArray(),
                DependencyStableKeys = s.DependencyStableKeys.ToArray(),
                Fingerprint = s.Fingerprint,
                BlockedReason = s.BlockedReason,
            }).ToArray(),
            Findings = plan.Findings.Select(f => new FindingPayload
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
            }).ToArray(),
        };

    private sealed class PlanPayload
    {
        public string DeploymentFingerprint { get; set; } = string.Empty;
        public Guid OriginalPlanId { get; set; }
        public string OriginalPlanFingerprint { get; set; } = string.Empty;
        public string? TargetRemoteIdentity { get; set; }
        public Guid? BaselineSnapshotId { get; set; }
        public Guid? ObservedSnapshotId { get; set; }
        public string? ExpectedStateDescriptor { get; set; }
        public Guid? ApprovalRequestId { get; set; }
        public ImpactRiskLevel RiskLevel { get; set; }
        public StepPayload[]? Steps { get; set; }
        public FindingPayload[]? Findings { get; set; }
    }

    private sealed class StepPayload
    {
        public Guid Id { get; set; }
        public int Sequence { get; set; }
        public RecoveryOperation Operation { get; set; }
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string StableKey { get; set; } = string.Empty;
        public string? CanonicalData { get; set; }
        public string? ExpectedFingerprint { get; set; }
        public string? BaselineFingerprint { get; set; }
        public string? ObservedFingerprintAtPlan { get; set; }
        public ConditionPayload[]? Preconditions { get; set; }
        public ConditionPayload[]? Postconditions { get; set; }
        public string[]? DependencyStableKeys { get; set; }
        public string Fingerprint { get; set; } = string.Empty;
        public string? BlockedReason { get; set; }
    }

    private sealed record ConditionPayload(string Code, string Message, string? Evidence);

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
}

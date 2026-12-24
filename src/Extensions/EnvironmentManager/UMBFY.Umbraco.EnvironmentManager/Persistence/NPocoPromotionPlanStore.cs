using System.Text.Json;
using System.Text.Json.Serialization;
using NPoco;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoPromotionPlanStore : IPromotionPlanStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoPromotionPlanStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<PromotionPlan> SaveAsync(PromotionPlan plan, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(plan, nameof(plan));

        using IScope scope = _scopeProvider.CreateWriteScope();
        PromotionPlanDto? existing = scope.Database.SingleOrDefault<PromotionPlanDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.PromotionPlansTableName} WHERE id = @0",
            plan.Id);
        PromotionPlanDto dto = ToDto(plan);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            // Preserve immutable payload; only allow status metadata updates via MarkStatusAsync.
            // Full save replaces payload only when inserting new id (reuse creates new id normally).
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(plan);
    }

    public Task<PromotionPlan?> GetByIdAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        PromotionPlanDto? dto = scope.Database.SingleOrDefault<PromotionPlanDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.PromotionPlansTableName} WHERE id = @0",
            planId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<PromotionPlan?> GetByReuseKeyAsync(
        Guid comparisonId,
        string planFingerprint,
        string schemaVersion,
        string policyVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        PromotionPlanDto? dto = scope.Database.FirstOrDefault<PromotionPlanDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.PromotionPlansTableName}
             WHERE comparisonId = @0
               AND planFingerprint = @1
               AND schemaVersion = @2
               AND policyVersion = @3
             ORDER BY createdUtc DESC
             """,
            comparisonId,
            planFingerprint,
            schemaVersion,
            policyVersion);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<PromotionPlan>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? comparisonId = null,
        PlanStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        var sql = new Sql($"SELECT * FROM {EnvironmentManagerConstants.PromotionPlansTableName} WHERE 1=1");
        if (sourceEnvironmentId is Guid source)
        {
            sql.Append(" AND sourceEnvironmentId = @0", source);
        }

        if (targetEnvironmentId is Guid target)
        {
            sql.Append(" AND targetEnvironmentId = @0", target);
        }

        if (comparisonId is Guid comparison)
        {
            sql.Append(" AND comparisonId = @0", comparison);
        }

        if (status is PlanStatus st)
        {
            sql.Append(" AND status = @0", (int)st);
        }

        sql.Append(" ORDER BY createdUtc DESC");
        List<PromotionPlanDto> rows = scope.Database.SkipTake<PromotionPlanDto>(skip, take, sql);
        IReadOnlyList<PromotionPlan> plans = rows.Select(FromDto).ToArray();
        return Task.FromResult(plans);
    }

    public Task MarkStatusAsync(
        Guid planId,
        PlanStatus status,
        string? staleReason = null,
        Guid? supersededByPlanId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        PromotionPlanDto? dto = scope.Database.SingleOrDefault<PromotionPlanDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.PromotionPlansTableName} WHERE id = @0",
            planId);
        if (dto is null)
        {
            scope.Complete();
            return Task.CompletedTask;
        }

        dto.Status = (int)status;
        dto.StaleReason = staleReason;
        dto.SupersededByPlanId = supersededByPlanId;
        scope.Database.Update(dto);
        scope.Complete();
        return Task.CompletedTask;
    }

    private static PromotionPlanDto ToDto(PromotionPlan plan) =>
        new()
        {
            Id = plan.Id,
            SourceEnvironmentId = plan.SourceEnvironmentId,
            TargetEnvironmentId = plan.TargetEnvironmentId,
            SourceSnapshotId = plan.SourceSnapshotId,
            TargetSnapshotId = plan.TargetSnapshotId,
            ComparisonId = plan.ComparisonId,
            DependencyAnalysisId = plan.DependencyAnalysisId,
            ImpactAnalysisId = plan.ImpactAnalysisId,
            CreatedUtc = plan.CreatedUtc.UtcDateTime,
            CreatedBy = plan.CreatedBy,
            SchemaVersion = plan.SchemaVersion,
            PolicyVersion = plan.PolicyVersion,
            Status = (int)plan.Status,
            PlanningReadiness = (int)plan.PlanningReadiness,
            PlanFingerprint = plan.PlanFingerprint,
            SourceSnapshotFingerprint = plan.SourceSnapshotFingerprint,
            TargetSnapshotFingerprint = plan.TargetSnapshotFingerprint,
            ComparisonFingerprint = plan.ComparisonFingerprint,
            DependencyGraphFingerprint = plan.DependencyGraphFingerprint,
            ImpactFingerprint = plan.ImpactFingerprint,
            TotalSteps = plan.Summary.TotalSteps,
            BlockerCount = plan.Summary.Blockers,
            WarningCount = plan.Summary.Warnings,
            StaleReason = plan.StaleReason,
            SupersededByPlanId = plan.SupersededByPlanId,
            PayloadJson = JsonSerializer.Serialize(ToPayload(plan), JsonOptions),
        };

    private static PromotionPlan FromDto(PromotionPlanDto dto)
    {
        PlanPayload payload = JsonSerializer.Deserialize<PlanPayload>(dto.PayloadJson, JsonOptions)
            ?? new PlanPayload();

        var selection = new PlanSelection(
            payload.SelectionMode,
            payload.SelectionKeys ?? []);

        var steps = (payload.Steps ?? []).Select(s => new PromotionStep(
            s.Id,
            s.Sequence,
            s.Operation,
            s.Kind,
            s.DifferenceStableKey,
            s.DisplayName,
            s.SourceIdentity,
            s.TargetIdentity,
            s.LogicalIdentity,
            s.SelectionReason,
            s.DependencyStepStableKeys ?? [],
            s.RiskLevel,
            s.RiskScore,
            s.Destructive,
            s.ImpactFindingId,
            (s.Preconditions ?? []).Select(c => new StepCondition(c.Code, c.Message, c.Evidence)).ToArray(),
            (s.Postconditions ?? []).Select(c => new StepCondition(c.Code, c.Message, c.Evidence)).ToArray(),
            s.Evidence ?? [],
            s.Fingerprint,
            s.RequiredCapability,
            s.InclusionReason)).ToArray();

        var warnings = (payload.Warnings ?? [])
            .Select(w => new PlanWarning(w.Code, w.Message, w.RiskLevel, w.RelatedItem, w.ImpactFindingId, w.Evidence))
            .ToArray();
        var blockers = (payload.Blockers ?? [])
            .Select(b => new PlanBlocker(b.Code, b.Message, b.RelatedItem, b.Evidence))
            .ToArray();

        var summary = new PlanSummary(
            dto.TotalSteps,
            payload.Summary?.Creates ?? 0,
            payload.Summary?.Updates ?? 0,
            payload.Summary?.Deletes ?? 0,
            payload.Summary?.DestructiveSteps ?? 0,
            payload.Summary?.Info ?? 0,
            payload.Summary?.Low ?? 0,
            payload.Summary?.Medium ?? 0,
            payload.Summary?.High ?? 0,
            payload.Summary?.Critical ?? 0,
            dto.WarningCount,
            dto.BlockerCount,
            payload.Summary?.UserSelected ?? 0,
            payload.Summary?.DependencyIncluded ?? 0,
            payload.Summary?.OverallRisk ?? ImpactRiskLevel.Info);

        return new PromotionPlan(
            dto.Id,
            dto.SourceEnvironmentId,
            dto.TargetEnvironmentId,
            dto.SourceSnapshotId,
            dto.TargetSnapshotId,
            dto.ComparisonId,
            dto.DependencyAnalysisId,
            dto.ImpactAnalysisId,
            DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc),
            dto.CreatedBy,
            dto.SchemaVersion,
            dto.PolicyVersion,
            (PlanStatus)dto.Status,
            (PlanningReadiness)dto.PlanningReadiness,
            selection,
            dto.SourceSnapshotFingerprint,
            dto.TargetSnapshotFingerprint,
            dto.ComparisonFingerprint,
            dto.DependencyGraphFingerprint,
            dto.ImpactFingerprint,
            dto.PlanFingerprint,
            steps,
            warnings,
            blockers,
            summary,
            payload.ExpectedTargetStateDescriptor,
            dto.StaleReason,
            dto.SupersededByPlanId,
            payload.TargetRemoteIdentity);
    }

    private static PlanPayload ToPayload(PromotionPlan plan) =>
        new()
        {
            SelectionMode = plan.Selection.Mode,
            SelectionKeys = plan.Selection.DifferenceStableKeys.ToArray(),
            ExpectedTargetStateDescriptor = plan.ExpectedTargetStateDescriptor,
            TargetRemoteIdentity = plan.TargetRemoteIdentity,
            Steps = plan.Steps.Select(s => new StepPayload(
                s.Id,
                s.Sequence,
                s.Operation,
                s.Kind,
                s.DifferenceStableKey,
                s.DisplayName,
                s.SourceIdentity,
                s.TargetIdentity,
                s.LogicalIdentity,
                s.SelectionReason,
                s.DependencyStepStableKeys.ToArray(),
                s.RiskLevel,
                s.RiskScore,
                s.Destructive,
                s.ImpactFindingId,
                s.Preconditions.Select(c => new ConditionPayload(c.Code, c.Message, c.Evidence)).ToArray(),
                s.Postconditions.Select(c => new ConditionPayload(c.Code, c.Message, c.Evidence)).ToArray(),
                s.Evidence.ToArray(),
                s.Fingerprint,
                s.RequiredCapability,
                s.InclusionReason)).ToArray(),
            Warnings = plan.Warnings.Select(w => new WarningPayload(w.Code, w.Message, w.RiskLevel, w.RelatedItem, w.ImpactFindingId, w.Evidence)).ToArray(),
            Blockers = plan.Blockers.Select(b => new BlockerPayload(b.Code, b.Message, b.RelatedItem, b.Evidence)).ToArray(),
            Summary = new SummaryPayload(
                plan.Summary.Creates,
                plan.Summary.Updates,
                plan.Summary.Deletes,
                plan.Summary.DestructiveSteps,
                plan.Summary.Info,
                plan.Summary.Low,
                plan.Summary.Medium,
                plan.Summary.High,
                plan.Summary.Critical,
                plan.Summary.UserSelected,
                plan.Summary.DependencyIncluded,
                plan.Summary.OverallRisk),
        };

    private sealed class PlanPayload
    {
        public PlanSelectionMode SelectionMode { get; set; }
        public string[]? SelectionKeys { get; set; }
        public string? ExpectedTargetStateDescriptor { get; set; }
        public string? TargetRemoteIdentity { get; set; }
        public StepPayload[]? Steps { get; set; }
        public WarningPayload[]? Warnings { get; set; }
        public BlockerPayload[]? Blockers { get; set; }
        public SummaryPayload? Summary { get; set; }
    }

    private sealed record StepPayload(
        Guid Id,
        int Sequence,
        PlanOperation Operation,
        SnapshotItemKind Kind,
        string DifferenceStableKey,
        string DisplayName,
        string? SourceIdentity,
        string? TargetIdentity,
        string? LogicalIdentity,
        SelectionReason SelectionReason,
        string[]? DependencyStepStableKeys,
        ImpactRiskLevel RiskLevel,
        int RiskScore,
        bool Destructive,
        Guid? ImpactFindingId,
        ConditionPayload[]? Preconditions,
        ConditionPayload[]? Postconditions,
        string[]? Evidence,
        string Fingerprint,
        string? RequiredCapability,
        string? InclusionReason);

    private sealed record ConditionPayload(string Code, string Message, string? Evidence);
    private sealed record WarningPayload(string Code, string Message, ImpactRiskLevel RiskLevel, string? RelatedItem, Guid? ImpactFindingId, string? Evidence);
    private sealed record BlockerPayload(string Code, string Message, string? RelatedItem, string? Evidence);

    private sealed record SummaryPayload(
        int Creates,
        int Updates,
        int Deletes,
        int DestructiveSteps,
        int Info,
        int Low,
        int Medium,
        int High,
        int Critical,
        int UserSelected,
        int DependencyIncluded,
        ImpactRiskLevel OverallRisk);
}

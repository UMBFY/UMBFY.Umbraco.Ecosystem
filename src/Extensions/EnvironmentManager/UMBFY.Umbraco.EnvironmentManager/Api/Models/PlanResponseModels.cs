using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class CreatePlanRequestModel
{
    public Guid? ImpactAnalysisId { get; set; }
    public PlanSelectionRequestModel? Selection { get; set; }
}

public sealed class PlanSelectionRequestModel
{
    public string Mode { get; set; } = "all";
    public string[]? DifferenceIds { get; set; }
}

public sealed class PlanSummaryResponseModel
{
    public required int TotalSteps { get; init; }
    public required int Creates { get; init; }
    public required int Updates { get; init; }
    public required int Deletes { get; init; }
    public required int DestructiveSteps { get; init; }
    public required int Info { get; init; }
    public required int Low { get; init; }
    public required int Medium { get; init; }
    public required int High { get; init; }
    public required int Critical { get; init; }
    public required int Warnings { get; init; }
    public required int Blockers { get; init; }
    public required int UserSelected { get; init; }
    public required int DependencyIncluded { get; init; }
    public required string OverallRisk { get; init; }
}

public sealed class PlanStepResponseModel
{
    public required Guid Id { get; init; }
    public required int Sequence { get; init; }
    public required string Operation { get; init; }
    public required string Kind { get; init; }
    public required string DifferenceStableKey { get; init; }
    public required string DisplayName { get; init; }
    public string? SourceIdentity { get; init; }
    public string? TargetIdentity { get; init; }
    public string? LogicalIdentity { get; init; }
    public required string SelectionReason { get; init; }
    public required IReadOnlyList<string> DependencyStepStableKeys { get; init; }
    public required string RiskLevel { get; init; }
    public required int RiskScore { get; init; }
    public required bool Destructive { get; init; }
    public Guid? ImpactFindingId { get; init; }
    public required IReadOnlyList<StepConditionResponseModel> Preconditions { get; init; }
    public required IReadOnlyList<StepConditionResponseModel> Postconditions { get; init; }
    public required IReadOnlyList<string> Evidence { get; init; }
    public required string Fingerprint { get; init; }
    public string? RequiredCapability { get; init; }
    public string? InclusionReason { get; init; }
}

public sealed class StepConditionResponseModel
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    public string? Evidence { get; init; }
}

public sealed class PlanBlockerResponseModel
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    public string? RelatedItem { get; init; }
    public string? Evidence { get; init; }
}

public sealed class PlanWarningResponseModel
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    public required string RiskLevel { get; init; }
    public string? RelatedItem { get; init; }
    public Guid? ImpactFindingId { get; init; }
    public string? Evidence { get; init; }
}

public sealed class PromotionPlanResponseModel
{
    public required Guid Id { get; init; }
    public required Guid SourceEnvironmentId { get; init; }
    public required Guid TargetEnvironmentId { get; init; }
    public required Guid SourceSnapshotId { get; init; }
    public required Guid TargetSnapshotId { get; init; }
    public required Guid ComparisonId { get; init; }
    public Guid? DependencyAnalysisId { get; init; }
    public required Guid ImpactAnalysisId { get; init; }
    public required DateTimeOffset CreatedUtc { get; init; }
    public string? CreatedBy { get; init; }
    public required string SchemaVersion { get; init; }
    public required string PolicyVersion { get; init; }
    public required string Status { get; init; }
    public required string PlanningReadiness { get; init; }
    public required string SelectionMode { get; init; }
    public required IReadOnlyList<string> SelectionKeys { get; init; }
    public required string PlanFingerprint { get; init; }
    public required string SourceSnapshotFingerprint { get; init; }
    public required string TargetSnapshotFingerprint { get; init; }
    public required string ComparisonFingerprint { get; init; }
    public required string DependencyGraphFingerprint { get; init; }
    public required string ImpactFingerprint { get; init; }
    public string? ExpectedTargetStateDescriptor { get; init; }
    public string? StaleReason { get; init; }
    public Guid? SupersededByPlanId { get; init; }
    public string? TargetRemoteIdentity { get; init; }
    public required PlanSummaryResponseModel Summary { get; init; }
    public required IReadOnlyList<PlanStepResponseModel> Steps { get; init; }
    public required IReadOnlyList<PlanWarningResponseModel> Warnings { get; init; }
    public required IReadOnlyList<PlanBlockerResponseModel> Blockers { get; init; }
}

public sealed class PreflightResponseModel
{
    public required Guid PlanId { get; init; }
    public required string Status { get; init; }
    public required DateTimeOffset CheckedUtc { get; init; }
    public required IReadOnlyList<PreflightCheckResponseModel> Checks { get; init; }
    public required IReadOnlyList<PlanWarningResponseModel> Warnings { get; init; }
    public required IReadOnlyList<PlanBlockerResponseModel> Blockers { get; init; }
}

public sealed class PreflightCheckResponseModel
{
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required string Status { get; init; }
    public required string Detail { get; init; }
}

public sealed class PlanFreshnessResponseModel
{
    public required string State { get; init; }
    public string? Reason { get; init; }
    public required string PlannedSourceFingerprint { get; init; }
    public required string PlannedTargetFingerprint { get; init; }
    public string? CurrentSourceFingerprint { get; init; }
    public string? CurrentTargetFingerprint { get; init; }
    public string? PlannedTargetIdentity { get; init; }
    public string? CurrentTargetIdentity { get; init; }
}

public static class PlanMapper
{
    public static PromotionPlanResponseModel Map(PromotionPlan plan, bool includeSteps = true) =>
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
            CreatedUtc = plan.CreatedUtc,
            CreatedBy = plan.CreatedBy,
            SchemaVersion = plan.SchemaVersion,
            PolicyVersion = plan.PolicyVersion,
            Status = plan.Status.ToString(),
            PlanningReadiness = plan.PlanningReadiness.ToString(),
            SelectionMode = plan.Selection.Mode.ToString(),
            SelectionKeys = plan.Selection.DifferenceStableKeys,
            PlanFingerprint = plan.PlanFingerprint,
            SourceSnapshotFingerprint = plan.SourceSnapshotFingerprint,
            TargetSnapshotFingerprint = plan.TargetSnapshotFingerprint,
            ComparisonFingerprint = plan.ComparisonFingerprint,
            DependencyGraphFingerprint = plan.DependencyGraphFingerprint,
            ImpactFingerprint = plan.ImpactFingerprint,
            ExpectedTargetStateDescriptor = plan.ExpectedTargetStateDescriptor,
            StaleReason = plan.StaleReason,
            SupersededByPlanId = plan.SupersededByPlanId,
            TargetRemoteIdentity = plan.TargetRemoteIdentity,
            Summary = MapSummary(plan.Summary),
            Steps = includeSteps ? plan.Steps.Select(MapStep).ToArray() : Array.Empty<PlanStepResponseModel>(),
            Warnings = plan.Warnings.Select(MapWarning).ToArray(),
            Blockers = plan.Blockers.Select(MapBlocker).ToArray(),
        };

    public static PreflightResponseModel Map(PreflightResult result) =>
        new()
        {
            PlanId = result.PlanId,
            Status = result.Status.ToString(),
            CheckedUtc = result.CheckedUtc,
            Checks = result.Checks.Select(c => new PreflightCheckResponseModel
            {
                Code = c.Code,
                Name = c.Name,
                Status = c.Status.ToString(),
                Detail = c.Detail,
            }).ToArray(),
            Warnings = result.Warnings.Select(MapWarning).ToArray(),
            Blockers = result.Blockers.Select(MapBlocker).ToArray(),
        };

    public static PlanFreshnessResponseModel Map(PlanFreshnessResult freshness) =>
        new()
        {
            State = freshness.State.ToString(),
            Reason = freshness.Reason,
            PlannedSourceFingerprint = freshness.PlannedSourceFingerprint,
            PlannedTargetFingerprint = freshness.PlannedTargetFingerprint,
            CurrentSourceFingerprint = freshness.CurrentSourceFingerprint,
            CurrentTargetFingerprint = freshness.CurrentTargetFingerprint,
            PlannedTargetIdentity = freshness.PlannedTargetIdentity,
            CurrentTargetIdentity = freshness.CurrentTargetIdentity,
        };

    public static PlanSelection ToSelection(PlanSelectionRequestModel? request)
    {
        if (request is null || string.Equals(request.Mode, "all", StringComparison.OrdinalIgnoreCase))
        {
            return PlanSelection.All();
        }

        return PlanSelection.Selected(request.DifferenceIds ?? Array.Empty<string>());
    }

    private static PlanSummaryResponseModel MapSummary(PlanSummary s) =>
        new()
        {
            TotalSteps = s.TotalSteps,
            Creates = s.Creates,
            Updates = s.Updates,
            Deletes = s.Deletes,
            DestructiveSteps = s.DestructiveSteps,
            Info = s.Info,
            Low = s.Low,
            Medium = s.Medium,
            High = s.High,
            Critical = s.Critical,
            Warnings = s.Warnings,
            Blockers = s.Blockers,
            UserSelected = s.UserSelected,
            DependencyIncluded = s.DependencyIncluded,
            OverallRisk = s.OverallRisk.ToString(),
        };

    private static PlanStepResponseModel MapStep(PromotionStep s) =>
        new()
        {
            Id = s.Id,
            Sequence = s.Sequence,
            Operation = s.Operation.ToString(),
            Kind = s.Kind.ToString(),
            DifferenceStableKey = s.DifferenceStableKey,
            DisplayName = s.DisplayName,
            SourceIdentity = s.SourceIdentity,
            TargetIdentity = s.TargetIdentity,
            LogicalIdentity = s.LogicalIdentity,
            SelectionReason = s.SelectionReason.ToString(),
            DependencyStepStableKeys = s.DependencyStepStableKeys,
            RiskLevel = s.RiskLevel.ToString(),
            RiskScore = s.RiskScore,
            Destructive = s.Destructive,
            ImpactFindingId = s.ImpactFindingId,
            Preconditions = s.Preconditions.Select(c => new StepConditionResponseModel
            {
                Code = c.Code,
                Message = c.Message,
                Evidence = c.Evidence,
            }).ToArray(),
            Postconditions = s.Postconditions.Select(c => new StepConditionResponseModel
            {
                Code = c.Code,
                Message = c.Message,
                Evidence = c.Evidence,
            }).ToArray(),
            Evidence = s.Evidence,
            Fingerprint = s.Fingerprint,
            RequiredCapability = s.RequiredCapability,
            InclusionReason = s.InclusionReason,
        };

    private static PlanWarningResponseModel MapWarning(PlanWarning w) =>
        new()
        {
            Code = w.Code,
            Message = w.Message,
            RiskLevel = w.RiskLevel.ToString(),
            RelatedItem = w.RelatedItem,
            ImpactFindingId = w.ImpactFindingId,
            Evidence = w.Evidence,
        };

    private static PlanBlockerResponseModel MapBlocker(PlanBlocker b) =>
        new()
        {
            Code = b.Code,
            Message = b.Message,
            RelatedItem = b.RelatedItem,
            Evidence = b.Evidence,
        };
}

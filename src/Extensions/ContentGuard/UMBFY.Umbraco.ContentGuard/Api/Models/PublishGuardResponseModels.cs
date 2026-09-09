namespace UMBFY.Umbraco.ContentGuard.Api.Models;

public sealed class PublishGuardEvaluateRequest
{
    public List<PublishGuardSourceRequest> Sources { get; init; } = [];
}

public sealed class PublishGuardSourceRequest
{
    public Guid SourceKey { get; init; }
    public List<string>? Cultures { get; init; }
}

public sealed class PublishGuardConfirmRequest
{
    public Guid SourceKey { get; init; }
    public string Fingerprint { get; init; } = string.Empty;
    public string Context { get; init; } = "*";
    public List<string>? Cultures { get; init; }
}

public sealed class PublishGuardBulkResponseModel
{
    public required IReadOnlyList<PublishGuardTargetResponseModel> Targets { get; init; }
    public required bool AnyBlocked { get; init; }
    public required bool AnyRequiresConfirmation { get; init; }
    public required bool AllSafeOrWarning { get; init; }
}

public sealed class PublishGuardTargetResponseModel
{
    public required Guid SourceKey { get; init; }
    public required string Decision { get; init; }
    public required string Reason { get; init; }
    public required string Fingerprint { get; init; }
    public required string Context { get; init; }
    public required int VisibleFindingTotal { get; init; }
    public required bool HasRestrictedFindings { get; init; }
    public required IReadOnlyList<PublishGuardFindingResponseModel> VisibleFindings { get; init; }
}

public sealed class PublishGuardFindingResponseModel
{
    public required string Code { get; init; }
    public required string Severity { get; init; }
    public Guid? TargetKey { get; init; }
    public required string TargetKind { get; init; }
    public string? TargetName { get; init; }
    public required string PropertyAlias { get; init; }
    public string? PropertyName { get; init; }
    public required string DependencyPath { get; init; }
    public required string DependencyPathDisplay { get; init; }
    public required string DependencyType { get; init; }
    public string? Culture { get; init; }
    public string? Segment { get; init; }
    public string? TargetState { get; init; }
    public string? EffectiveCulture { get; init; }
    public required bool CanNavigate { get; init; }
}

public sealed class PublishGuardConfirmResponseModel
{
    public required bool Confirmed { get; init; }
    public required string Fingerprint { get; init; }
    public required string Context { get; init; }
}

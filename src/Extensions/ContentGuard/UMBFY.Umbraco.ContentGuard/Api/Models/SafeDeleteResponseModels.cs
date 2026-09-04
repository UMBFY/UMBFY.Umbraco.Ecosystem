namespace UMBFY.Umbraco.ContentGuard.Api.Models;

public sealed class SafeDeleteEvaluateRequest
{
    public List<SafeDeleteTargetRequest> Targets { get; init; } = [];
}

public sealed class SafeDeleteTargetRequest
{
    public Guid TargetKey { get; init; }
    public string TargetKind { get; init; } = "content";
}

public sealed class SafeDeleteConfirmRequest
{
    public Guid TargetKey { get; init; }
    public string TargetKind { get; init; } = "content";
    public string Fingerprint { get; init; } = string.Empty;
}

public sealed class SafeDeleteBulkResponseModel
{
    public required IReadOnlyList<SafeDeleteTargetResponseModel> Targets { get; init; }
    public required bool AnyBlocked { get; init; }
    public required bool AnyRequiresConfirmation { get; init; }
    public required bool AllSafeOrWarning { get; init; }
}

public sealed class SafeDeleteTargetResponseModel
{
    public required Guid TargetKey { get; init; }
    public required string TargetKind { get; init; }
    public required string Decision { get; init; }
    public required string Reason { get; init; }
    public required string Fingerprint { get; init; }
    public string? TargetDisplayName { get; init; }
    public required int VisibleDependencyTotal { get; init; }
    public required bool HasRestrictedDependencies { get; init; }
    public required IReadOnlyList<WhereUsedItemResponseModel> VisibleItems { get; init; }
}

public sealed class SafeDeleteConfirmResponseModel
{
    public required bool Confirmed { get; init; }
    public required string Fingerprint { get; init; }
}

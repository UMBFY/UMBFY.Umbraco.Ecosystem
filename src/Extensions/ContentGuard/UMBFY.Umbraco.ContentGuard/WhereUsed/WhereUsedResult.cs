using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public sealed class WhereUsedResult
{
    public required WhereUsedStatus Status { get; init; }
    public Guid TargetKey { get; init; }
    public DependencyTargetKind TargetKind { get; init; }
    public IReadOnlyList<WhereUsedItem> Items { get; init; } = [];
    public int Total { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; }
    public bool IndexHealthy { get; init; } = true;
    public bool IndexMayBeStale { get; init; }
}

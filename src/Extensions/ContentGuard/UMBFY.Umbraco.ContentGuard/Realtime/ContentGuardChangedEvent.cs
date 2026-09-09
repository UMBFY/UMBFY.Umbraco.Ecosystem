namespace UMBFY.Umbraco.ContentGuard.Realtime;

/// <summary>
/// Coarse Content Guard invalidation kinds. Payloads are hints only — clients must re-query Management APIs.
/// </summary>
public enum ContentGuardChangeKind
{
    DependencyChanged = 0,
    ContentStateChanged = 1,
    MediaStateChanged = 2,
    IndexInitializing = 3,
    IndexRebuilding = 4,
    IndexReady = 5,
    IndexFailed = 6,
    HealthInvalidated = 7,
    IndexProgress = 8,
}

/// <summary>
/// Optional rebuild progress hint. Never includes property values, names, or dependency graphs.
/// </summary>
public sealed record ContentGuardIndexProgressHint(
    string? State,
    int? ProcessedSources,
    int? TotalSources,
    int? Relationships);

/// <summary>
/// Bounded invalidation envelope. Never includes property values, names, or dependency graphs.
/// </summary>
public sealed record ContentGuardChangedEvent(
    string EventId,
    ContentGuardChangeKind Kind,
    Guid? SourceKey,
    Guid? TargetKey,
    string? ResourceKind,
    string? Culture,
    DateTimeOffset Timestamp,
    ContentGuardIndexProgressHint? Index = null)
{
    public static ContentGuardChangedEvent Create(
        ContentGuardChangeKind kind,
        Guid? sourceKey = null,
        Guid? targetKey = null,
        string? resourceKind = null,
        string? culture = null,
        TimeProvider? time = null,
        ContentGuardIndexProgressHint? index = null) =>
        new(
            Guid.NewGuid().ToString("N"),
            kind,
            sourceKey,
            targetKey,
            resourceKind,
            culture,
            (time ?? TimeProvider.System).GetUtcNow(),
            index);
}

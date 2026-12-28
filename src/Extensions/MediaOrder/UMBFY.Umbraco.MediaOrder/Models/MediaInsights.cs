namespace UMBFY.Umbraco.MediaOrder.Models;

public sealed class MediaInsights
{
    /// <summary>Indexed files (folders excluded) inside the caller's media start nodes.</summary>
    public required long TotalItems { get; init; }

    /// <summary>Logical size of those files as recorded by Umbraco (not physical disk usage).</summary>
    public required long TotalBytes { get; init; }

    public required IReadOnlyDictionary<string, int> CountByMediaType { get; init; }

    /// <summary>Count and size per media type, largest group first.</summary>
    public IReadOnlyList<MediaInsightTypeStat> Types { get; init; } = [];

    public required long LargeFileCount { get; init; }

    public required long MissingMetadataCount { get; init; }

    public required long DuplicateGroupCount { get; init; }

    public required long LargeFileThresholdBytes { get; init; }

    /// <summary>True when duplicate detection is enabled and figures are meaningful.</summary>
    public required bool DuplicateDetectionEnabled { get; init; }

    /// <summary>True when the figures cover only the caller's start nodes, not the whole library.</summary>
    public bool IsScoped { get; init; }

    /// <summary>Items whose last indexing attempt failed (inside the caller's scope).</summary>
    public long FailedCount { get; init; }

    /// <summary>Top indexed files by size the caller may access (up to 10).</summary>
    public IReadOnlyList<MediaInsightFileItem> LargestFiles { get; init; } = [];

    /// <summary>Most recently uploaded files the caller may access (up to 10).</summary>
    public IReadOnlyList<MediaInsightFileItem> RecentUploads { get; init; } = [];
}

public sealed class MediaInsightTypeStat
{
    public required string MediaTypeAlias { get; init; }

    public required int Count { get; init; }

    public required long TotalBytes { get; init; }
}

public sealed class MediaInsightFileItem
{
    public required Guid MediaKey { get; init; }

    public required string Name { get; init; }

    public required long FileSizeBytes { get; init; }

    public string? Extension { get; init; }

    public string? MediaTypeAlias { get; init; }

    public DateTime? CreateDateUtc { get; init; }
}

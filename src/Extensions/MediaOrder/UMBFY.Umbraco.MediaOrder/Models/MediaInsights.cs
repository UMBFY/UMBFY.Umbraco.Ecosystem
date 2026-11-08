namespace UMBFY.Umbraco.MediaOrder.Models;

public sealed class MediaInsights
{
    public required long TotalItems { get; init; }

    public required long TotalBytes { get; init; }

    public required IReadOnlyDictionary<string, int> CountByMediaType { get; init; }

    public required long LargeFileCount { get; init; }

    public required long MissingMetadataCount { get; init; }

    public required long DuplicateGroupCount { get; init; }

    public required long LargeFileThresholdBytes { get; init; }

    /// <summary>True when duplicate detection is enabled and figures are meaningful.</summary>
    public required bool DuplicateDetectionEnabled { get; init; }

    /// <summary>Top indexed files by size the caller may access (up to 10).</summary>
    public IReadOnlyList<MediaInsightFileItem> LargestFiles { get; init; } = [];
}

public sealed class MediaInsightFileItem
{
    public required Guid MediaKey { get; init; }

    public required string Name { get; init; }

    public required long FileSizeBytes { get; init; }

    public string? Extension { get; init; }

    public string? MediaTypeAlias { get; init; }
}

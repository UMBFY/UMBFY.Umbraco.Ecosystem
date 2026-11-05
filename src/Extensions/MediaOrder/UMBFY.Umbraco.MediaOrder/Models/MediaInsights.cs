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
}
